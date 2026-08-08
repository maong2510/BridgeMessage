using Bridge.Domain;

namespace Bridge.Connectors.Abstractions;

/// <summary>
/// The only surface the core is allowed to know about a chat platform. Desktop automation,
/// FlaUI and any Zalo/Viber specific detail stay behind implementations of this interface.
/// </summary>
public interface IChatConnector
{
    ChatPlatform Platform { get; }

    Task<IReadOnlyList<ChatConversation>> GetConversationsAsync(CancellationToken ct);

    Task<SendResult> SendTextAsync(SendTextRequest request, CancellationToken ct);

    IAsyncEnumerable<IncomingChatMessage> WatchMessagesAsync(CancellationToken ct);

    Task<ConnectorHealth> GetHealthAsync(CancellationToken ct);
}
