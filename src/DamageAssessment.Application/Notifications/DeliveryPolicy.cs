namespace DamageAssessment.Application.Notifications;

/// <summary>
/// Webhook delivery settings (BL-93, BL-98, BL-100, BL-101). Defaults are the approved values; the "Outbox" configuration
/// section can override them, tests use short ones. Invalid values are rejected when they are set, so a bad setting stops
/// the start instead of failing on the first delivery.
/// </summary>
public sealed class DeliveryPolicy
{
    private static readonly TimeSpan[] DefaultBackoff = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10)];

    private TimeSpan[] _backoff = [];
    private int _maxFailedAttempts = 5;
    private TimeSpan _leaseDuration = TimeSpan.FromSeconds(30);
    private TimeSpan _attemptTimeout = TimeSpan.FromSeconds(5);
    private int _perCorporationConcurrency = 2;
    private int _globalConcurrency = 16;
    private TimeSpan _pollInterval = TimeSpan.FromSeconds(1);

    /// <summary>After this many failed attempts in total the event becomes Failed (BL-93).</summary>
    public int MaxFailedAttempts { get => _maxFailedAttempts; init => _maxFailedAttempts = AtLeastOne(value); }

    /// <summary>
    /// Wait before the next attempt, indexed by the number of failures so far minus one; the last value repeats (BL-98). Empty
    /// means the default schedule 5 s, 30 s, 2 min, 10 min. It is empty rather than pre-filled so that a configured schedule
    /// replaces the default instead of being appended to it by the configuration binder.
    /// </summary>
    public IReadOnlyList<TimeSpan> Backoff
    {
        get => _backoff.AsReadOnly();
        init => _backoff = value.All(d => d > TimeSpan.Zero)
            ? [.. value]
            : throw new ArgumentOutOfRangeException(nameof(value), "Every backoff delay must be greater than zero.");
    }

    /// <summary>
    /// How long a claim is valid (BL-100). A delivery is claimed right before it is sent, so this only has to exceed the attempt
    /// timeout plus the time to record the result.
    /// </summary>
    public TimeSpan LeaseDuration { get => _leaseDuration; init => _leaseDuration = Positive(value); }

    public TimeSpan AttemptTimeout { get => _attemptTimeout; init => _attemptTimeout = Positive(value); }

    /// <summary>Concurrent deliveries one corporation may have open (BL-101).</summary>
    public int PerCorporationConcurrency { get => _perCorporationConcurrency; init => _perCorporationConcurrency = AtLeastOne(value); }

    public int GlobalConcurrency { get => _globalConcurrency; init => _globalConcurrency = AtLeastOne(value); }

    public TimeSpan PollInterval { get => _pollInterval; init => _pollInterval = Positive(value); }

    /// <summary>The delay before the next attempt after <paramref name="failedAttempts"/> failures, or null when the event is out of attempts.</summary>
    public TimeSpan? DelayAfterFailure(int failedAttempts)
    {
        if (failedAttempts >= MaxFailedAttempts)
        {
            return null;
        }

        var schedule = _backoff.Length > 0 ? _backoff : DefaultBackoff;
        return schedule[Math.Min(failedAttempts, schedule.Length) - 1];
    }

    private static int AtLeastOne(int value) =>
        value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), "Must be at least 1.");

    private static TimeSpan Positive(TimeSpan value) =>
        value > TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value), "Must be greater than zero.");
}
