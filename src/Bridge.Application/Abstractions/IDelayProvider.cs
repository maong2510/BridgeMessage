namespace Bridge.Application.Abstractions;

/// <summary>
/// Retry backoff goes through this so tests can exercise the retry path without waiting real seconds.
/// </summary>
public interface IDelayProvider
{
    Task DelayAsync(TimeSpan delay, CancellationToken ct);
}

public sealed class TaskDelayProvider : IDelayProvider
{
    public Task DelayAsync(TimeSpan delay, CancellationToken ct) => Task.Delay(delay, ct);
}
