using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace DamageAssessment.IntegrationTests;

/// <summary>
/// A real HTTP receiver on a random local port (BL-99). Each path behaves as the test configures it: status code, delay,
/// or a gate the test opens later. It records every call when it arrives, before any delay.
/// </summary>
internal sealed class WebhookReceiver : IAsyncDisposable
{
    internal sealed record Hit(string Path, Guid EventId, Guid RequestId, string Type, int Sequence);

    internal sealed class Behavior
    {
        public int StatusCode { get; set; } = 200;

        public TimeSpan Delay { get; set; }

        /// <summary>When set, the receiver does not answer until this task completes.</summary>
        public Task? Gate { get; set; }
    }

    private readonly ConcurrentDictionary<string, Behavior> _behaviors = new();
    private readonly ConcurrentQueue<Hit> _hits = new();
    private int _inFlight;
    private WebApplication? _app;

    public string BaseUrl { get; private set; } = string.Empty;

    public IReadOnlyCollection<Hit> Hits => [.. _hits];

    /// <summary>The highest number of calls that were open at the same time.</summary>
    public int MaxConcurrent { get; private set; }

    public Behavior For(string path) => _behaviors.GetOrAdd(path, _ => new Behavior());

    public string UrlFor(string path) => $"{BaseUrl}/hooks/{path}";

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        _app = builder.Build();
        _app.MapPost("/hooks/{path}", async (string path, JsonElement body, HttpContext context) =>
        {
            _hits.Enqueue(new Hit(path, body.GetProperty("eventId").GetGuid(), body.GetProperty("requestId").GetGuid(),
                body.GetProperty("type").GetString()!, body.GetProperty("sequence").GetInt32()));
            var behavior = For(path);
            var open = Interlocked.Increment(ref _inFlight);
            lock (_hits)
            {
                MaxConcurrent = Math.Max(MaxConcurrent, open);
            }

            try
            {
                if (behavior.Delay > TimeSpan.Zero)
                {
                    await Task.Delay(behavior.Delay, context.RequestAborted);
                }

                if (behavior.Gate is not null)
                {
                    await behavior.Gate.WaitAsync(context.RequestAborted);
                }

                return Results.StatusCode(behavior.StatusCode);
            }
            catch (OperationCanceledException)
            {
                return Results.StatusCode(499); // the sender gave up
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        });
        await _app.StartAsync();
        BaseUrl = _app.Urls.First();
    }

    /// <summary>Waits (polling, with a limit) until at least <paramref name="count"/> calls arrived on <paramref name="path"/>.</summary>
    public async Task WaitForHitsAsync(string path, int count)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (_hits.Count(h => h.Path == path) < count)
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}
