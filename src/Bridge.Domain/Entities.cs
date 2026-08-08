namespace Bridge.Domain;

public class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public TenantStatus Status { get; set; } = TenantStatus.Active;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public ChatPlatform Platform { get; set; }

    /// <summary>Stable identifier from the connector when available. Preferred over DisplayName as identity.</summary>
    public string? ExternalConversationId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Identity fallback when the connector cannot expose a stable id.</summary>
    public string? Fingerprint { get; set; }

    public ClaimStatus ClaimStatus { get; set; } = ClaimStatus.Unclaimed;
    public DateTimeOffset? ClaimedAt { get; set; }
    public Guid? ClaimedBySetupSessionId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset? LastSeenAt { get; set; }
}

public class BridgeMapping
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid ZaloConversationId { get; set; }
    public Guid ViberConversationId { get; set; }
    public bool SyncZaloToViber { get; set; } = true;
    public bool SyncViberToZalo { get; set; } = true;
    public bool Enabled { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class BridgeMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid MappingId { get; set; }

    public ChatPlatform SourcePlatform { get; set; }
    public Guid SourceConversationId { get; set; }
    public string? SourceMessageId { get; set; }
    public string? SenderId { get; set; }
    public string SenderName { get; set; } = string.Empty;
    public ChatMessageType MessageType { get; set; } = ChatMessageType.Text;
    public string Text { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }

    public ChatPlatform DestinationPlatform { get; set; }
    public Guid DestinationConversationId { get; set; }
    public string? DestinationMessageId { get; set; }

    public BridgeMessageStatus Status { get; set; } = BridgeMessageStatus.Pending;
    public int RetryCount { get; set; }
    public string? Error { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
