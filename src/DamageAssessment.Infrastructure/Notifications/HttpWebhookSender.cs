using System.Net.Http.Json;
using DamageAssessment.Application.Notifications;

namespace DamageAssessment.Infrastructure.Notifications;

/// <summary>POSTs the event as JSON. One long-lived client (connections are pooled and refreshed), redirects are not followed.</summary>
internal sealed class HttpWebhookSender(DeliveryPolicy policy) : IWebhookSender, IDisposable
{
    private readonly HttpClient _client = new(new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
    {
        Timeout = Timeout.InfiniteTimeSpan, // the per-attempt timeout below is the only one
    };

    public async Task<DeliveryResult> SendAsync(string webhookUrl, OutboxDelivery delivery, CancellationToken cancellationToken)
    {
        var payload = new WebhookPayload(delivery.EventId, delivery.RequestId, delivery.Type, delivery.OccurredAtUtc, delivery.Sequence);
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(policy.AttemptTimeout);
        try
        {
            using var response = await _client.PostAsJsonAsync(webhookUrl, payload, attempt.Token);
            return response.IsSuccessStatusCode ? DeliveryResult.Success : DeliveryResult.Failure($"HTTP {(int)response.StatusCode}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return DeliveryResult.Failure("timeout");
        }
        catch (HttpRequestException ex)
        {
            return DeliveryResult.Failure($"connection error: {ex.HttpRequestError}");
        }
        catch (Exception ex) when (ex is UriFormatException or InvalidOperationException or NotSupportedException)
        {
            return DeliveryResult.Failure("invalid webhook URL"); // for example a relative URL or an ftp:// scheme
        }
    }

    public void Dispose() => _client.Dispose();
}
