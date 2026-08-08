using Bridge.Domain;

namespace Bridge.Application.Relay;

/// <summary>
/// Why an inbound message was or was not relayed. Every branch is named so logs and tests can assert
/// the reason instead of only observing that nothing happened.
/// </summary>
public enum RelayOutcome
{
    Queued = 0,

    /// <summary>Conversation is not claimed by any tenant — discarded before persistence, body never logged.</summary>
    IgnoredUnclaimed,

    /// <summary>Message was written by the bridge account itself, or matches something we just sent.</summary>
    IgnoredOwnMessage,

    IgnoredNoMapping,
    IgnoredMappingDisabled,
    IgnoredDirectionDisabled,
    IgnoredDestinationUnavailable,
    IgnoredDuplicate,
    IgnoredUnsupportedType
}

public sealed record RelayDecision(RelayOutcome Outcome, Guid? BridgeMessageId = null)
{
    public bool Relayed => Outcome == RelayOutcome.Queued;

    public static RelayDecision Ignored(RelayOutcome outcome) => new(outcome);
}

/// <summary>A resolved source -> destination hop, already checked for tenant, mapping and direction.</summary>
public sealed record RelayRoute(
    Guid TenantId,
    Guid MappingId,
    Conversation Source,
    Conversation Destination);

public sealed record RouteResult(RelayOutcome Outcome, RelayRoute? Route)
{
    public static RouteResult Ok(RelayRoute route) => new(RelayOutcome.Queued, route);
    public static RouteResult Rejected(RelayOutcome outcome) => new(outcome, null);
}

/// <summary>
/// What the sender needs, flattened. It deliberately carries no entity references: by the time the
/// item is dequeued the DbContext that produced it is long gone.
/// </summary>
public sealed record RelayWorkItem(
    Guid BridgeMessageId,
    ChatPlatform DestinationPlatform,
    string? DestinationExternalConversationId,
    string DestinationDisplayName,
    string Text);
