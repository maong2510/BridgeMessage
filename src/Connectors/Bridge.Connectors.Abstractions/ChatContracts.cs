using Bridge.Domain;

namespace Bridge.Connectors.Abstractions;

/// <summary>A conversation as the connector sees it, before any claim/registry check.</summary>
public sealed record ChatConversation(
    ChatPlatform Platform,
    string? ExternalConversationId,
    string DisplayName,
    string? Fingerprint,
    bool IsActive);

public sealed record SendTextRequest(
    string? ExternalConversationId,
    string DisplayName,
    string Text);

public sealed record SendResult(
    bool Success,
    string? ExternalMessageId,
    string? ErrorCode,
    string? ErrorMessage)
{
    public static SendResult Ok(string? externalMessageId = null) =>
        new(true, externalMessageId, null, null);

    public static SendResult Fail(string errorCode, string errorMessage) =>
        new(false, null, errorCode, errorMessage);
}

public sealed record IncomingChatMessage(
    ChatPlatform Platform,
    string? ExternalConversationId,
    string ConversationDisplayName,
    string? ExternalMessageId,
    string? SenderId,
    string SenderName,
    bool SentByBridgeAccount,
    ChatMessageType MessageType,
    string Text,
    DateTimeOffset Timestamp);

public sealed record ConnectorHealth(
    ConnectorState State,
    string? Detail,
    DateTimeOffset CheckedAt)
{
    public static ConnectorHealth Ready(string? detail = null) =>
        new(ConnectorState.Ready, detail, DateTimeOffset.UtcNow);
}
