using Bridge.Application.Relay;

namespace Bridge.Agent;

public sealed class RelaySenderService(
    IRelayQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<RelaySenderService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Relay sender started");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var item = await queue.DequeueAsync(stoppingToken);

                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var sender = scope.ServiceProvider.GetRequiredService<RelaySender>();
                    await sender.SendAsync(item, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Unhandled error sending message {MessageId}", item.BridgeMessageId);
                }
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Relay sender stopped");
        }
    }
}
