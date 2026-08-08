using System.Threading.Channels;

namespace Bridge.Application.Relay;

public interface IRelayQueue
{
    ValueTask EnqueueAsync(RelayWorkItem item, CancellationToken ct);

    ValueTask<RelayWorkItem> DequeueAsync(CancellationToken ct);

    bool TryDequeue(out RelayWorkItem item);

    int Count { get; }
}

/// <summary>
/// Decouples reading from a chat window from typing into another one. Bounded on purpose: if the
/// destination connector stalls, backpressure onto the reader is better than an unbounded queue
/// quietly growing for hours on a machine that is meant to run unattended.
/// </summary>
public sealed class RelayQueue : IRelayQueue
{
    private readonly Channel<RelayWorkItem> _channel;

    public RelayQueue(int capacity = 1000)
    {
        _channel = Channel.CreateBounded<RelayWorkItem>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });
    }

    public int Count => _channel.Reader.Count;

    public ValueTask EnqueueAsync(RelayWorkItem item, CancellationToken ct) =>
        _channel.Writer.WriteAsync(item, ct);

    public ValueTask<RelayWorkItem> DequeueAsync(CancellationToken ct) =>
        _channel.Reader.ReadAsync(ct);

    public bool TryDequeue(out RelayWorkItem item) => _channel.Reader.TryRead(out item!);
}
