using Bridge.Application.Abstractions;
using Bridge.Domain;

namespace Bridge.Application.Relay;

public interface IBridgeMappingResolver
{
    Task<RouteResult> ResolveAsync(Conversation source, CancellationToken ct);
}

/// <summary>
/// Turns a claimed source conversation into the destination it should be relayed to, or an explicit
/// reason why it should not be. Direction flags are checked here rather than at send time so a
/// one-way mapping never produces a persisted message that is doomed to be dropped later.
/// </summary>
public sealed class BridgeMappingResolver(IBridgeRepository repository) : IBridgeMappingResolver
{
    public async Task<RouteResult> ResolveAsync(Conversation source, CancellationToken ct)
    {
        if (source.TenantId is not { } tenantId)
        {
            return RouteResult.Rejected(RelayOutcome.IgnoredUnclaimed);
        }

        var mapping = await repository.FindMappingForConversationAsync(source, ct);
        if (mapping is null)
        {
            return RouteResult.Rejected(RelayOutcome.IgnoredNoMapping);
        }

        // A mapping row that points at another tenant's conversation is a data bug, not a route.
        // Refusing it here keeps one corrupted row from becoming a cross-tenant leak.
        if (mapping.TenantId != tenantId)
        {
            return RouteResult.Rejected(RelayOutcome.IgnoredNoMapping);
        }

        if (!mapping.Enabled)
        {
            return RouteResult.Rejected(RelayOutcome.IgnoredMappingDisabled);
        }

        var directionEnabled = source.Platform switch
        {
            ChatPlatform.Zalo => mapping.SyncZaloToViber,
            ChatPlatform.Viber => mapping.SyncViberToZalo,
            _ => false
        };

        if (!directionEnabled)
        {
            return RouteResult.Rejected(RelayOutcome.IgnoredDirectionDisabled);
        }

        var destinationId = source.Platform == ChatPlatform.Zalo
            ? mapping.ViberConversationId
            : mapping.ZaloConversationId;

        var destination = await repository.GetConversationAsync(destinationId, ct);
        if (destination is null || !destination.IsActive
            || destination.ClaimStatus != ClaimStatus.Claimed
            || destination.TenantId != tenantId)
        {
            return RouteResult.Rejected(RelayOutcome.IgnoredDestinationUnavailable);
        }

        return RouteResult.Ok(new RelayRoute(tenantId, mapping.Id, source, destination));
    }
}
