using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Bridge.Domain;

namespace Bridge.Application.Relay;

public interface IDeduplicator
{
    /// <summary>
    /// Records an inbound message as seen. Returns false when it was already seen inside the window —
    /// desktop connectors re-read the same visible rows whenever the chat window repaints.
    /// </summary>
    bool TryMarkInbound(ChatPlatform platform, string conversationKey, string? externalMessageId, string senderName, string text);

    /// <summary>Records text we just delivered, so the same text coming back is recognised as our own echo.</summary>
    void MarkOutbound(ChatPlatform destinationPlatform, string conversationKey, string text);

    bool IsRecentOutbound(ChatPlatform platform, string conversationKey, string text);
}

/// <summary>
/// Second layer of the anti-loop defence. The primary layer is <c>SentByBridgeAccount</c> on the
/// inbound message; this fingerprint cache catches the case where the connector cannot tell who wrote
/// a row — which on a desktop UI happens more often than one would like.
///
/// Entries expire on a sliding wall-clock TTL rather than being hashed into fixed time buckets: a
/// bucket boundary falling between send and read-back would silently miss the echo.
/// </summary>
public sealed class Deduplicator(RelayOptions options, TimeProvider timeProvider) : IDeduplicator
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _inbound = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _outbound = new();

    public bool TryMarkInbound(
        ChatPlatform platform, string conversationKey, string? externalMessageId, string senderName, string text)
    {
        var key = string.IsNullOrWhiteSpace(externalMessageId)
            ? Hash(platform, conversationKey, $"{senderName}{text}")
            : Hash(platform, conversationKey, $"id:{externalMessageId}");

        return TryAdd(_inbound, key);
    }

    public void MarkOutbound(ChatPlatform destinationPlatform, string conversationKey, string text) =>
        TryAdd(_outbound, Hash(destinationPlatform, conversationKey, text));

    public bool IsRecentOutbound(ChatPlatform platform, string conversationKey, string text)
    {
        var now = timeProvider.GetUtcNow();
        Prune(_outbound, now);
        return _outbound.TryGetValue(Hash(platform, conversationKey, text), out var seenAt)
            && now - seenAt <= options.DedupWindow;
    }

    private bool TryAdd(ConcurrentDictionary<string, DateTimeOffset> cache, string key)
    {
        var now = timeProvider.GetUtcNow();
        Prune(cache, now);

        if (cache.TryGetValue(key, out var seenAt) && now - seenAt <= options.DedupWindow)
        {
            return false;
        }

        cache[key] = now;
        return true;
    }

    private void Prune(ConcurrentDictionary<string, DateTimeOffset> cache, DateTimeOffset now)
    {
        foreach (var entry in cache)
        {
            if (now - entry.Value > options.DedupWindow)
            {
                cache.TryRemove(entry.Key, out _);
            }
        }
    }

    private static string Hash(ChatPlatform platform, string conversationKey, string payload)
    {
        var raw = $"{(int)platform}{conversationKey}{IMessageFormatter.Normalize(payload)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }
}
