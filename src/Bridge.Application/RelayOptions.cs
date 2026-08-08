namespace Bridge.Application;

public sealed class RelayOptions
{
    /// <summary>Total attempts per outbound message, including the first one.</summary>
    public int MaxSendAttempts { get; set; } = 3;

    public TimeSpan InitialRetryDelay { get; set; } = TimeSpan.FromSeconds(2);
    public double RetryBackoffFactor { get; set; } = 2.0;
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long an outbound fingerprint stays in the anti-loop cache. Must outlive the delay between
    /// sending a message and the connector reading it back off the destination window.
    /// </summary>
    public TimeSpan DedupWindow { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Off by default so relayed text matches the Phase 1 acceptance format exactly
    /// (<c>[ZALO] Minh</c>). Turning it on appends <c> - HH:mm</c> to the header line.
    /// </summary>
    public bool IncludeTimestamp { get; set; }

    public TimeSpan RetryDelayFor(int attempt)
    {
        var factor = Math.Pow(RetryBackoffFactor, Math.Max(0, attempt - 1));
        var ticks = InitialRetryDelay.Ticks * factor;
        return ticks >= MaxRetryDelay.Ticks ? MaxRetryDelay : TimeSpan.FromTicks((long)ticks);
    }
}
