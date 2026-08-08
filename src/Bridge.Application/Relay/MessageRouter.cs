using Bridge.Application.Abstractions;
using Bridge.Connectors.Abstractions;
using Bridge.Domain;
using Microsoft.Extensions.Logging;

namespace Bridge.Application.Relay;

/// <summary>
/// The single entry point for anything a connector reads. The order of the checks below is the
/// security contract from docs/ROADMAP.md 1.1: identify -> registry check -> process or discard.
/// Nothing about an unclaimed conversation is persisted, and its body is never logged, because the
/// bridge accounts are shared across tenants and a stray group in the sidebar belongs to someone else.
/// </summary>
public sealed class MessageRouter(
    IBridgeRepository repository,
    IBridgeMappingResolver resolver,
    IDeduplicator deduplicator,
    IMessageFormatter formatter,
    IRelayQueue queue,
    TimeProvider timeProvider,
    ILogger<MessageRouter> logger)
{
    public async Task<RelayDecision> RouteAsync(IncomingChatMessage message, CancellationToken ct)
    {
        if (message.MessageType != ChatMessageType.Text)
        {
            return RelayDecision.Ignored(RelayOutcome.IgnoredUnsupportedType);
        }

        var source = await repository.FindConversationAsync(
            message.Platform, message.ExternalConversationId, ConversationKey.Fingerprint(message), ct);

        if (source is null || source.ClaimStatus != ClaimStatus.Claimed || source.TenantId is null)
        {
            // Deliberately no conversation name and no body: this group may belong to a stranger.
            logger.LogDebug("Discarded message from unclaimed conversation on {Platform}", message.Platform);
            return RelayDecision.Ignored(RelayOutcome.IgnoredUnclaimed);
        }

        if (message.SentByBridgeAccount)
        {
            return RelayDecision.Ignored(RelayOutcome.IgnoredOwnMessage);
        }

        var sourceKey = ConversationKey.For(source);

        // Safety net for connectors that cannot attribute a sender: if we typed this exact text into
        // this exact conversation seconds ago, it is our own echo coming back, not a user message.
        if (deduplicator.IsRecentOutbound(source.Platform, sourceKey, message.Text))
        {
            logger.LogDebug("Ignored echo of bridge output in conversation {ConversationId}", source.Id);
            return RelayDecision.Ignored(RelayOutcome.IgnoredOwnMessage);
        }

        var routeResult = await resolver.ResolveAsync(source, ct);
        if (routeResult.Route is not { } route)
        {
            logger.LogDebug(
                "Not relaying message from conversation {ConversationId}: {Outcome}",
                source.Id, routeResult.Outcome);
            return RelayDecision.Ignored(routeResult.Outcome);
        }

        var isNew = deduplicator.TryMarkInbound(
            message.Platform, sourceKey, message.ExternalMessageId, message.SenderName, message.Text);

        var bridgeMessage = BuildMessage(message, route, formatter.Format(message));

        if (!isNew)
        {
            // Recorded rather than dropped silently: a rising IgnoredDuplicate count is how we find out
            // a connector has started re-reading the same rows.
            bridgeMessage.Status = BridgeMessageStatus.IgnoredDuplicate;
            await repository.AddMessageAsync(bridgeMessage, ct);
            return new RelayDecision(RelayOutcome.IgnoredDuplicate, bridgeMessage.Id);
        }

        await repository.AddMessageAsync(bridgeMessage, ct);

        await queue.EnqueueAsync(new RelayWorkItem(
            bridgeMessage.Id,
            route.Destination.Platform,
            route.Destination.ExternalConversationId,
            route.Destination.DisplayName,
            bridgeMessage.Text), ct);

        return new RelayDecision(RelayOutcome.Queued, bridgeMessage.Id);
    }

    private BridgeMessage BuildMessage(IncomingChatMessage message, RelayRoute route, string formattedText)
    {
        var now = timeProvider.GetUtcNow();
        return new BridgeMessage
        {
            TenantId = route.TenantId,
            MappingId = route.MappingId,
            SourcePlatform = route.Source.Platform,
            SourceConversationId = route.Source.Id,
            SourceMessageId = message.ExternalMessageId,
            SenderId = message.SenderId,
            SenderName = message.SenderName,
            MessageType = message.MessageType,
            Text = formattedText,
            Timestamp = message.Timestamp,
            DestinationPlatform = route.Destination.Platform,
            DestinationConversationId = route.Destination.Id,
            Status = BridgeMessageStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };
    }
}

public static class ConversationKey
{
    /// <summary>
    /// Stable key for the dedup caches. It must produce the same value for a conversation whether we
    /// are reading from it or writing to it, otherwise the echo check never matches.
    /// </summary>
    public static string For(Conversation conversation) =>
        conversation.ExternalConversationId is { Length: > 0 } id ? id
        : conversation.Fingerprint is { Length: > 0 } fp ? fp
        : conversation.DisplayName;

    public static string For(string? externalConversationId, string displayName) =>
        externalConversationId is { Length: > 0 } id ? id : displayName;

    /// <summary>Identity fallback when the connector cannot expose a stable conversation id.</summary>
    public static string Fingerprint(IncomingChatMessage message) => message.ConversationDisplayName;
}
