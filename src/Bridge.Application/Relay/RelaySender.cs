using Bridge.Application.Abstractions;
using Bridge.Connectors.Abstractions;
using Bridge.Domain;
using Microsoft.Extensions.Logging;

namespace Bridge.Application.Relay;

/// <summary>
/// Delivers one queued item, retrying with bounded exponential backoff. It is a plain class rather
/// than a hosted service so tests can drive a single delivery to completion without a host, and so
/// the application layer stays free of any hosting dependency.
/// </summary>
public sealed class RelaySender(
    IBridgeRepository repository,
    IChatConnectorRegistry connectors,
    IDeduplicator deduplicator,
    IDelayProvider delay,
    RelayOptions options,
    TimeProvider timeProvider,
    ILogger<RelaySender> logger)
{
    public async Task<BridgeMessageStatus> SendAsync(RelayWorkItem item, CancellationToken ct)
    {
        var message = await repository.GetMessageAsync(item.BridgeMessageId, ct)
            ?? throw new InvalidOperationException(
                $"BridgeMessage {item.BridgeMessageId} was queued but is not in the store.");

        var connector = connectors.Get(item.DestinationPlatform);
        var request = new SendTextRequest(
            item.DestinationExternalConversationId, item.DestinationDisplayName, item.Text);

        await SetStatusAsync(message, BridgeMessageStatus.Sending, ct);

        for (var attempt = 1; attempt <= options.MaxSendAttempts; attempt++)
        {
            var result = await connector.SendTextAsync(request, ct);

            if (result.Success)
            {
                // Fingerprint the delivered text before anything can read it back off the destination
                // window, otherwise the echo arrives before we know it is ours.
                deduplicator.MarkOutbound(
                    item.DestinationPlatform,
                    ConversationKey.For(item.DestinationExternalConversationId, item.DestinationDisplayName),
                    item.Text);

                message.DestinationMessageId = result.ExternalMessageId;
                message.RetryCount = attempt - 1;
                message.Error = null;
                await SetStatusAsync(message, BridgeMessageStatus.Sent, ct);

                logger.LogInformation(
                    "Relayed message {MessageId} to {Platform} on attempt {Attempt}",
                    message.Id, item.DestinationPlatform, attempt);
                return BridgeMessageStatus.Sent;
            }

            message.RetryCount = attempt;
            message.Error = $"{result.ErrorCode}: {result.ErrorMessage}";
            await SetStatusAsync(message, BridgeMessageStatus.Sending, ct);

            logger.LogWarning(
                "Send attempt {Attempt}/{Max} for message {MessageId} failed: {ErrorCode}",
                attempt, options.MaxSendAttempts, message.Id, result.ErrorCode);

            if (attempt < options.MaxSendAttempts)
            {
                await delay.DelayAsync(options.RetryDelayFor(attempt), ct);
            }
        }

        await SetStatusAsync(message, BridgeMessageStatus.Failed, ct);
        logger.LogError(
            "Giving up on message {MessageId} after {Attempts} attempts: {Error}",
            message.Id, options.MaxSendAttempts, message.Error);
        return BridgeMessageStatus.Failed;
    }

    private async Task SetStatusAsync(BridgeMessage message, BridgeMessageStatus status, CancellationToken ct)
    {
        message.Status = status;
        message.UpdatedAt = timeProvider.GetUtcNow();
        await repository.UpdateMessageAsync(message, ct);
    }
}
