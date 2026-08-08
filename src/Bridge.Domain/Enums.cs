namespace Bridge.Domain;

public enum ChatPlatform
{
    Zalo = 1,
    Viber = 2
}

public enum TenantStatus
{
    Active = 1,
    Suspended = 2
}

/// <summary>
/// Unclaimed conversations must never reach the persistence pipeline — see docs/ROADMAP.md section 1.1.
/// </summary>
public enum ClaimStatus
{
    Unclaimed = 0,
    Claimed = 1,
    Disconnected = 2
}

public enum ChatMessageType
{
    Text = 1
}

public enum BridgeMessageStatus
{
    Pending = 0,
    Sending = 1,
    Sent = 2,
    Failed = 3,
    IgnoredDuplicate = 4
}

public enum ConnectorState
{
    NotRunning = 0,
    Starting = 1,
    LoggedOut = 2,
    Ready = 3,
    Degraded = 4,
    Failed = 5
}
