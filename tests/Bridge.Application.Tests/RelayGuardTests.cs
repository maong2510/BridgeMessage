using Bridge.Application.Relay;
using Bridge.Application.Tests.Support;
using Bridge.Domain;
using FluentAssertions;

namespace Bridge.Application.Tests;

/// <summary>
/// Guards around the nine mandatory relay checks: the unclaimed-conversation invariant, the second
/// anti-loop layer, and the mapping edge cases that produce no route.
/// </summary>
public class RelayGuardTests
{
    [Fact]
    public async Task Unknown_conversation_is_discarded_without_touching_persistence()
    {
        var h = new RelayTestHarness();
        var (_, zalo, _, _) = h.AddBridgedTenant();
        var stranger = new Conversation
        {
            Platform = ChatPlatform.Zalo,
            ExternalConversationId = "someone-elses-group",
            DisplayName = "Nhom la"
        };

        var decision = await h.RouteAsync(h.Inbound(stranger, "Ai do", "Tin nhan rieng tu"));

        decision.Outcome.Should().Be(RelayOutcome.IgnoredUnclaimed);
        decision.BridgeMessageId.Should().BeNull();
        h.Repository.Messages.Should().BeEmpty();
        h.Queue.Count.Should().Be(0);
        zalo.Should().NotBeNull();
    }

    [Theory]
    [InlineData(ClaimStatus.Unclaimed)]
    [InlineData(ClaimStatus.Disconnected)]
    public async Task Known_but_unclaimed_conversation_is_discarded_before_persistence(ClaimStatus status)
    {
        var h = new RelayTestHarness();
        var tenant = h.AddTenant();
        var zalo = h.AddConversation(tenant.Id, ChatPlatform.Zalo, "z1", "Zalo Group", status);
        var viber = h.AddConversation(tenant.Id, ChatPlatform.Viber, "v1", "Viber Group");
        h.AddMapping(tenant.Id, zalo, viber);

        var decision = await h.RouteAsync(h.Inbound(zalo, "Minh", "Hello"));

        decision.Outcome.Should().Be(RelayOutcome.IgnoredUnclaimed);
        h.Repository.Messages.Should().BeEmpty();
        h.Viber.SentMessages.Should().BeEmpty();
    }

    [Fact]
    public async Task Echo_of_bridge_output_is_ignored_even_when_the_sender_cannot_be_attributed()
    {
        var h = new RelayTestHarness();
        var (_, zalo, viber, _) = h.AddBridgedTenant();

        await h.RelayAsync(h.Inbound(zalo, "Minh", "Hello"));

        // Same text read back off the Viber window, but the connector could not tell it was ours.
        var echo = await h.RelayAsync(h.Inbound(viber, "Unknown", "[ZALO] Minh\nHello"));

        echo.Outcome.Should().Be(RelayOutcome.IgnoredOwnMessage);
        h.Zalo.SentMessages.Should().BeEmpty();
    }

    [Fact]
    public async Task Duplicate_is_relayed_again_once_the_dedup_window_has_passed()
    {
        var h = new RelayTestHarness();
        var (_, zalo, _, _) = h.AddBridgedTenant();
        var message = h.Inbound(zalo, "Minh", "Hello", messageId: "zalo-1");

        await h.RelayAsync(message);
        h.Time.Advance(h.Options.DedupWindow + TimeSpan.FromSeconds(1));
        var second = await h.RelayAsync(message);

        second.Outcome.Should().Be(RelayOutcome.Queued);
        h.Viber.SentMessages.Should().HaveCount(2);
    }

    [Fact]
    public async Task Claimed_conversation_without_a_mapping_is_not_relayed()
    {
        var h = new RelayTestHarness();
        var tenant = h.AddTenant();
        var zalo = h.AddConversation(tenant.Id, ChatPlatform.Zalo, "z1", "Zalo Group");

        var decision = await h.RouteAsync(h.Inbound(zalo, "Minh", "Hello"));

        decision.Outcome.Should().Be(RelayOutcome.IgnoredNoMapping);
        h.Repository.Messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Mapping_pointing_across_tenants_does_not_produce_a_route()
    {
        var h = new RelayTestHarness();
        var tenantA = h.AddTenant("A");
        var tenantB = h.AddTenant("B");
        var zaloA = h.AddConversation(tenantA.Id, ChatPlatform.Zalo, "a-zalo", "A Zalo");
        var viberB = h.AddConversation(tenantB.Id, ChatPlatform.Viber, "b-viber", "B Viber");

        // A corrupted row: the mapping belongs to A but points at B's group.
        h.AddMapping(tenantA.Id, zaloA, viberB);

        var decision = await h.RouteAsync(h.Inbound(zaloA, "Minh", "Hello"));

        decision.Outcome.Should().Be(RelayOutcome.IgnoredDestinationUnavailable);
        h.Viber.SentMessages.Should().BeEmpty();
        h.Repository.Messages.Should().BeEmpty();
    }

    [Fact]
    public async Task Non_text_message_is_not_relayed()
    {
        var h = new RelayTestHarness();
        var (_, zalo, _, _) = h.AddBridgedTenant();
        var message = h.Inbound(zalo, "Minh", "photo.jpg") with { MessageType = (ChatMessageType)99 };

        var decision = await h.RouteAsync(message);

        decision.Outcome.Should().Be(RelayOutcome.IgnoredUnsupportedType);
        h.Repository.Messages.Should().BeEmpty();
    }
}
