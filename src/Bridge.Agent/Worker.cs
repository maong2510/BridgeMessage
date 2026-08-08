using Bridge.Connectors.Abstractions;

namespace Bridge.Agent;

/// <summary>
/// Phase 0 placeholder: reports connector health so the host is observably alive.
/// The relay loop itself lands in Phase 1.
/// </summary>
public class Worker(ILogger<Worker> logger, IEnumerable<IChatConnector> connectors) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            foreach (var connector in connectors)
            {
                var health = await connector.GetHealthAsync(stoppingToken);
                logger.LogInformation(
                    "Connector health {Platform} {Result} {Detail}",
                    connector.Platform, health.State, health.Detail);
            }

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
