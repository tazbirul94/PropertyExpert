using DamageAssessment.Application.Notifications;

namespace DamageAssessment.Api.Notifications;

/// <summary>
/// Runs the dispatcher on a timer. Finding due corporations is done one poll at a time (a stalled database cannot pile up
/// queries); the deliveries it starts run on their own, so a slow webhook keeps only its own corporation busy (BL-96).
/// </summary>
internal sealed partial class OutboxWorker(OutboxDispatcher dispatcher, DeliveryPolicy policy, TimeProvider clock, ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var running = new List<Task>();
        using var timer = new PeriodicTimer(policy.PollInterval, clock);
        try
        {
            do
            {
                running.RemoveAll(t => t.IsCompleted);
                try
                {
                    running.AddRange((await dispatcher.StartCycleAsync(stoppingToken)).Select(t => ObserveAsync(t, stoppingToken)));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogPassFailed(ex);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }

        // Interrupted deliveries are not recorded as failures; their leases expire and the events are claimed again (BL-95).
        await Task.WhenAll(running);
    }

    private async Task ObserveAsync(Task serving, CancellationToken stoppingToken)
    {
        try
        {
            await serving;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            LogPassFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox delivery pass failed; it is retried on the next poll.")]
    private partial void LogPassFailed(Exception exception);
}
