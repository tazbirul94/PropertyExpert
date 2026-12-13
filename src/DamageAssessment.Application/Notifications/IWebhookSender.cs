namespace DamageAssessment.Application.Notifications;

public interface IWebhookSender
{
    /// <summary>
    /// Sends one event. Any non-2xx answer, timeout or connection error is a failed result, never an exception (BL-93);
    /// only cancellation by <paramref name="cancellationToken"/> (shutdown) throws.
    /// </summary>
    Task<DeliveryResult> SendAsync(string webhookUrl, OutboxDelivery delivery, CancellationToken cancellationToken);
}
