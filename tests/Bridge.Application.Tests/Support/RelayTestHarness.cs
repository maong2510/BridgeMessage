using Bridge.Application.Abstractions;
using Bridge.Application.Relay;
using Bridge.Connectors.Abstractions;
using Bridge.Connectors.Fake;
using Bridge.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bridge.Application.Tests.Support;

internal sealed class TestTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

/// <summary>Retry backoff without the wall clock, so the retry tests finish in milliseconds.</summary>
internal sealed class NoDelayProvider : IDelayProvider
{
    public List<TimeSpan> Delays { get; } = [];

    public Task DelayAsync(TimeSpan delay, CancellationToken ct)
    {
        Delays.Add(delay);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Wires the real router, resolver, deduplicator, queue and sender around an in-memory store and two
/// fake connectors. Tests exercise production classes end to end — only storage and the clock are
/// substituted, so a routing bug cannot hide behind a test double.
/// </summary>
internal sealed class RelayTestHarness
{
    public RelayTestHarness(RelayOptions? options = null)
    {
        Options = options ?? new RelayOptions { MaxSendAttempts = 3 };
        Time = new TestTimeProvider(new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.Zero));

        Zalo = new FakeChatConnector(ChatPlatform.Zalo);
        Viber = new FakeChatConnector(ChatPlatform.Viber);

        Repository = new InMemoryBridgeRepository();
        Queue = new RelayQueue();
        Deduplicator = new Deduplicator(Options, Time);
        Delay = new NoDelayProvider();

        var formatter = new MessageFormatter(Options);
        var registry = new ChatConnectorRegistry(new IChatConnector[] { Zalo, Viber });

        Router = new MessageRouter(
            Repository,
            new BridgeMappingResolver(Repository),
            Deduplicator,
            formatter,
            Queue,
            Time,
            NullLogger<MessageRouter>.Instance);

        Sender = new RelaySender(
            Repository, registry, Deduplicator, Delay, Options, Time, NullLogger<RelaySender>.Instance);
    }

    public RelayOptions Options { get; }
    public TestTimeProvider Time { get; }
    public NoDelayProvider Delay { get; }
    public InMemoryBridgeRepository Repository { get; }
    public RelayQueue Queue { get; }
    public Deduplicator Deduplicator { get; }
    public FakeChatConnector Zalo { get; }
    public FakeChatConnector Viber { get; }
    public MessageRouter Router { get; }
    public RelaySender Sender { get; }

    public Tenant AddTenant(string code = "T1")
    {
        var tenant = new Tenant { Code = code, Name = code };
        Repository.Tenants.Add(tenant);
        return tenant;
    }

    public Conversation AddConversation(
        Guid? tenantId, ChatPlatform platform, string externalId, string displayName,
        ClaimStatus claimStatus = ClaimStatus.Claimed)
    {
        var conversation = new Conversation
        {
            TenantId = tenantId,
            Platform = platform,
            ExternalConversationId = externalId,
            DisplayName = displayName,
            ClaimStatus = claimStatus
        };
        Repository.Conversations.Add(conversation);
        return conversation;
    }

    public BridgeMapping AddMapping(
        Guid tenantId, Conversation zalo, Conversation viber,
        bool zaloToViber = true, bool viberToZalo = true, bool enabled = true)
    {
        var mapping = new BridgeMapping
        {
            TenantId = tenantId,
            ZaloConversationId = zalo.Id,
            ViberConversationId = viber.Id,
            SyncZaloToViber = zaloToViber,
            SyncViberToZalo = viberToZalo,
            Enabled = enabled
        };
        Repository.Mappings.Add(mapping);
        return mapping;
    }

    /// <summary>A tenant with a claimed Zalo group, a claimed Viber group and a two-way mapping.</summary>
    public (Tenant Tenant, Conversation Zalo, Conversation Viber, BridgeMapping Mapping) AddBridgedTenant(
        string code = "T1", bool zaloToViber = true, bool viberToZalo = true, bool enabled = true)
    {
        var tenant = AddTenant(code);
        var zalo = AddConversation(tenant.Id, ChatPlatform.Zalo, $"{code}-zalo", $"{code} Zalo Group");
        var viber = AddConversation(tenant.Id, ChatPlatform.Viber, $"{code}-viber", $"{code} Viber Group");
        var mapping = AddMapping(tenant.Id, zalo, viber, zaloToViber, viberToZalo, enabled);
        return (tenant, zalo, viber, mapping);
    }

    public IncomingChatMessage Inbound(
        Conversation conversation, string sender, string text,
        string? messageId = null, bool sentByBridgeAccount = false) =>
        new(conversation.Platform,
            conversation.ExternalConversationId,
            conversation.DisplayName,
            messageId ?? $"msg-{Guid.NewGuid():N}",
            sender.ToLowerInvariant(),
            sender,
            sentByBridgeAccount,
            ChatMessageType.Text,
            text,
            Time.GetUtcNow());

    public Task<RelayDecision> RouteAsync(IncomingChatMessage message) =>
        Router.RouteAsync(message, CancellationToken.None);

    /// <summary>Sends everything currently queued and returns the resulting statuses in order.</summary>
    public async Task<List<BridgeMessageStatus>> DrainAsync()
    {
        var statuses = new List<BridgeMessageStatus>();
        while (Queue.TryDequeue(out var item))
        {
            statuses.Add(await Sender.SendAsync(item, CancellationToken.None));
        }
        return statuses;
    }

    /// <summary>Routes a message and immediately delivers whatever it queued.</summary>
    public async Task<RelayDecision> RelayAsync(IncomingChatMessage message)
    {
        var decision = await RouteAsync(message);
        await DrainAsync();
        return decision;
    }
}
