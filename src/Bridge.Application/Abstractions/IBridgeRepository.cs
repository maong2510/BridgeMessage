using Bridge.Domain;

namespace Bridge.Application.Abstractions;

/// <summary>
/// The persistence surface the relay needs. Owned by the application layer so the router and sender
/// can be tested without a database, and so storage can change without touching relay logic.
/// </summary>
public interface IBridgeRepository
{
    /// <summary>
    /// Resolves conversation identity. <paramref name="externalConversationId"/> wins when the connector
    /// exposes one; <paramref name="fingerprint"/> is the fallback for platforms that only give a title.
    /// </summary>
    Task<Conversation?> FindConversationAsync(
        ChatPlatform platform, string? externalConversationId, string? fingerprint, CancellationToken ct);

    Task<Conversation?> GetConversationAsync(Guid id, CancellationToken ct);

    Task<BridgeMapping?> FindMappingForConversationAsync(Conversation conversation, CancellationToken ct);

    Task AddMessageAsync(BridgeMessage message, CancellationToken ct);

    Task<BridgeMessage?> GetMessageAsync(Guid id, CancellationToken ct);

    Task UpdateMessageAsync(BridgeMessage message, CancellationToken ct);
}
