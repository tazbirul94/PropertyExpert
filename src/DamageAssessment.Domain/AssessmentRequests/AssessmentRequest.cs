using DamageAssessment.Domain.Corporations;

namespace DamageAssessment.Domain.AssessmentRequests;

/// <summary>
/// The assessment request aggregate: routing result, lifecycle, documents and audit history.
/// Time is always passed in, never read (NFR-06). Every applied change increments <see cref="Version"/> and appends one history entry.
/// </summary>
public sealed class AssessmentRequest
{
    public const int MaxDocuments = 20;

    // Collections are private and exposed only as read-only wrappers: handing out the List itself as IReadOnlyList
    // would let any caller cast it back and bypass version, history and the document limit.

    private readonly List<DocumentType> _submittedDocuments;
    private readonly List<DocumentType> _documents;
    private readonly List<HistoryEntry> _history = [];

    private AssessmentRequest(Guid id, Guid corporationId, IntakeData intake, DateTimeOffset nowUtc)
    {
        Id = id;
        CorporationId = corporationId;
        ExternalOrderId = intake.ExternalOrderId;
        CountryCode = intake.CountryCode;
        Currency = intake.Currency;
        EstimatedDamageAmount = intake.EstimatedDamageAmount;
        DamageType = intake.DamageType;
        IncidentDate = intake.IncidentDate;
        IsEmergency = intake.IsEmergency;
        _submittedDocuments = [.. intake.Documents];
        _documents = [.. intake.Documents];
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
        Version = 1;
    }

    // For the ORM only: EF Core materializes persisted requests through this constructor and sets the state afterwards.
    private AssessmentRequest()
    {
        ExternalOrderId = CountryCode = Currency = string.Empty;
        _submittedDocuments = [];
        _documents = [];
    }

    public Guid Id { get; }

    public Guid CorporationId { get; }

    public string ExternalOrderId { get; }

    public string CountryCode { get; }

    public string Currency { get; }

    public decimal EstimatedDamageAmount { get; }

    public DamageType DamageType { get; }

    public DateOnly IncidentDate { get; }

    public bool IsEmergency { get; }

    /// <summary>The documents as originally submitted; never changes, used for idempotent comparison (BL-42).</summary>
    public IReadOnlyList<DocumentType> SubmittedDocuments => _submittedDocuments.AsReadOnly();

    /// <summary>All documents held now: submitted plus added later, duplicates kept (BL-60).</summary>
    public IReadOnlyList<DocumentType> Documents => _documents.AsReadOnly();

    public AssessmentStatus Status { get; private set; }

    public ReviewRoute Route { get; private set; }

    public RoutingReason RoutingReason { get; private set; }

    /// <summary>ETag source: starts at 1, +1 per applied change (BL-72).</summary>
    public int Version { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    /// <summary>Audit entries in ascending version order (BL-79).</summary>
    public IReadOnlyList<HistoryEntry> History => _history.AsReadOnly();

    /// <summary>What a ManualReview request still lacks; empty for every other route (BL-31).</summary>
    public IReadOnlyList<MissingDocument> MissingDocuments =>
        Route == ReviewRoute.ManualReview ? RoutingPolicy.MissingDocuments(_documents) : [];

    public static AssessmentRequest Create(
        Guid id, Guid corporationId, IntakeData intake, RoutingConfiguration configuration, DateTimeOffset nowUtc)
    {
        var decision = RoutingPolicy.Decide(
            intake.IsEmergency, intake.EstimatedDamageAmount, intake.DamageType, intake.Documents, configuration);

        var request = new AssessmentRequest(id, corporationId, intake, nowUtc)
        {
            Route = decision.Route,
            RoutingReason = decision.Reason,
            Status = decision.Route == ReviewRoute.ManualReview ? AssessmentStatus.AwaitingDocuments : AssessmentStatus.Open,
        };
        request._history.Add(new HistoryEntry(
            request.Version, nowUtc, AuditTrigger.Created, null, request.Status, null, request.Route));
        return request;
    }

    /// <summary>
    /// True when a resubmission carries the same data as the original submission (BL-41, BL-42): documents as a set,
    /// amount numerically, the order id case-sensitive. The current documents and status are deliberately not compared.
    /// </summary>
    public bool IsEquivalentTo(IntakeData intake) =>
        ExternalOrderId == intake.ExternalOrderId
        && CountryCode == intake.CountryCode
        && Currency == intake.Currency
        && EstimatedDamageAmount == intake.EstimatedDamageAmount
        && DamageType == intake.DamageType
        && IncidentDate == intake.IncidentDate
        && IsEmergency == intake.IsEmergency
        && _submittedDocuments.ToHashSet().SetEquals(intake.Documents);

    /// <summary>
    /// Adds documents. The limit is checked before the status because an invalid body (400) is answered before a
    /// disallowed status (409). Routing rules 1-3 are never evaluated again (BL-62).
    /// </summary>
    public ChangeResult AddDocuments(IReadOnlyCollection<DocumentType> documents, DateTimeOffset nowUtc)
    {
        ArgumentOutOfRangeException.ThrowIfZero(documents.Count);

        if (_documents.Count + documents.Count > MaxDocuments)
        {
            return ChangeResult.DocumentLimitExceeded;
        }

        if (Status is AssessmentStatus.Completed or AssessmentStatus.Cancelled)
        {
            return ChangeResult.NotAllowedInStatus;
        }

        var statusBefore = Status;
        var routeBefore = Route;
        _documents.AddRange(documents);

        if (Status == AssessmentStatus.AwaitingDocuments && RoutingPolicy.MissingDocuments(_documents).Count == 0)
        {
            Status = AssessmentStatus.Open;
            Route = ReviewRoute.AutomaticReview;
            RoutingReason = RoutingReason.LateDocumentsCompleted;
        }

        Record(AuditTrigger.DocumentsAdded, statusBefore, routeBefore, nowUtc);
        return ChangeResult.Applied;
    }

    /// <summary>Start, Complete or Cancel according to the table of BL-51. Never changes the route.</summary>
    public ChangeResult Apply(TransitionAction action, DateTimeOffset nowUtc)
    {
        (AssessmentStatus To, AuditTrigger Trigger)? transition = (Status, action) switch
        {
            (AssessmentStatus.Open, TransitionAction.Start) => (AssessmentStatus.InReview, AuditTrigger.Started),
            (AssessmentStatus.InReview, TransitionAction.Complete) => (AssessmentStatus.Completed, AuditTrigger.Completed),
            (AssessmentStatus.AwaitingDocuments or AssessmentStatus.Open or AssessmentStatus.InReview, TransitionAction.Cancel)
                => (AssessmentStatus.Cancelled, AuditTrigger.Cancelled),
            _ => null,
        };

        if (transition is not { } next)
        {
            return ChangeResult.NotAllowedInStatus;
        }

        var statusBefore = Status;
        Status = next.To;
        Record(next.Trigger, statusBefore, Route, nowUtc);
        return ChangeResult.Applied;
    }

    private void Record(AuditTrigger trigger, AssessmentStatus statusBefore, ReviewRoute routeBefore, DateTimeOffset nowUtc)
    {
        Version++;
        UpdatedAtUtc = nowUtc;
        _history.Add(new HistoryEntry(Version, nowUtc, trigger, statusBefore, Status, routeBefore, Route));
    }
}
