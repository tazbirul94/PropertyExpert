using DamageAssessment.Application.AssessmentRequests.Validation;
using DamageAssessment.Application.Common;

namespace DamageAssessment.Application.AssessmentRequests.Queries;

/// <summary>Lists the calling corporation's requests, newest first, one page at a time (BL-81..BL-83).</summary>
public sealed class ListAssessmentRequestsHandler(IAssessmentRequestRepository requests)
{
    public async Task<Result<AssessmentRequestPage>> HandleAsync(Guid corporationId, ListRequestsQuery query, CancellationToken cancellationToken)
    {
        var errors = new List<FieldError>();
        var filter = ListQueryParser.Parse(query, errors);
        if (filter is null)
        {
            return Results.Failure<AssessmentRequestPage>(AssessmentRequestErrors.InvalidFilter(errors));
        }

        var found = await requests.ListAsync(corporationId, filter, cancellationToken);
        if (found.Count <= filter.PageSize)
        {
            return Results.Success(new AssessmentRequestPage(found.ToList().AsReadOnly(), null));
        }

        // The repository fetched one extra item only to prove that a next page exists; the cursor points at the last item that is returned.
        var items = found.Take(filter.PageSize).ToList().AsReadOnly();
        var last = items[^1];
        return Results.Success(new AssessmentRequestPage(items, new PageCursor(last.CreatedAtUtc, last.Id).Encode()));
    }
}
