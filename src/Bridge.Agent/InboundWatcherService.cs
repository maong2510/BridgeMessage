using Bridge.Application.Abstractions;
using Bridge.Application.Relay;

namespace Bridge.Agent;

/// <summary>
/// Reads every connector's inbound stream and hands each message to the router. One task per
/// connector so a stalled Zalo window cannot stop Viber from being read.
/// </summary>
public sealed class InboundWatcherService(
    IChatConnectorRegistry connectors,
    IServiceScopeFactory scopeFactory,
    ILogger<InboundWatcherService> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(connectors.All.Select(c => WatchAsync(c, stoppingToken)));

    private async Task WatchAsync(Bridge.Connectors.Abstractions.IChatConnector connector, CancellationToken ct)
    {
        logger.LogInformation("Watching inbound messages on {Platform}", connector.Platform);

        try
        {
            await foreach (var message in connector.WatchMessagesAsync(ct))
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var router = scope.ServiceProvider.GetRequiredService<MessageRouter>();
                    var decision = await router.RouteAsync(message, ct);

                    logger.LogInformation(
                        "Inbound {Platform} -> {Outcome}", connector.Platform, decision.Outcome);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // One malformed message must not take the watcher down: on a 24/7 unattended PC a
                    // dead watcher is indistinguishable from a quiet chat.
                    logger.LogError(ex, "Failed to route an inbound {Platform} message", connector.Platform);
                }
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Stopped watching {Platform}", connector.Platform);
        }
    }
}
