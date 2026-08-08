using Bridge.Application.Relay;
using Bridge.Application.Tests.Support;
using Bridge.Domain;
using FluentAssertions;

namespace Bridge.Application.Tests;

/// <summary>
/// The nine checks Phase 1 of the roadmap requires before the phase may be closed. Each test name
/// maps to one numbered requirement so a reviewer can match them without reading the bodies.
/// </summary>
public class MessageRelayTests
{
    // 1
    [Fact]
    public async Task Zalo_message_is_relayed_to_the_mapped_Viber_conversation()
    {
        var h = new RelayTestHarness();
        var (_, zalo, viber, _) = h.AddBridgedTenant();

        var decision = await h.RelayAsync(h.Inbound(zalo, "Minh", "Hello"));

        decision.Outcome.Should().Be(RelayOutcome.Queued);
        var sent = h.Viber.SentMessages.Should().ContainSingle().Subject;
        sent.Text.Should().Be("[ZALO] Minh\nHello");
        sent.ExternalConversationId.Should().Be(viber.ExternalConversationId);
        h.Zalo.SentMessages.Should().BeEmpty();
        h.Repository.Messages.Single().Status.Should().Be(BridgeMessageStatus.Sent);
    }

    // 2
    [Fact]
    public async Task Viber_message_is_relayed_to_the_mapped_Zalo_conversation()
    {
        var h = new RelayTestHarness();
        var (_, zalo, viber, _) = h.AddBridgedTenant();

        var decision = await h.RelayAsync(h.Inbound(viber, "Lan", "Chao Minh"));

        decision.Outcome.Should().Be(RelayOutcome.Queued);
        var sent = h.Zalo.SentMessages.Should().ContainSingle().Subject;
        sent.Text.Should().Be("[VIBER] Lan\nChao Minh");
        sent.ExternalConversationId.Should().Be(zalo.ExternalConversationId);
        h.Viber.SentMessages.Should().BeEmpty();
    }

    // 3
    [Fact]
    public async Task Disabled_direction_is_not_relayed_while_the_other_direction_still_works()
    {
        var h = new RelayTestHarness();
        var (_, zalo, viber, _) = h.AddBridgedTenant(zaloToViber: false);

        var blocked = await h.RelayAsync(h.Inbound(zalo, "Minh", "Hello"));
        var allowed = await h.RelayAsync(h.Inbound(viber, "Lan", "Chao"));

        blocked.Outcome.Should().Be(RelayOutcome.IgnoredDirectionDisabled);
        h.Viber.SentMessages.Should().BeEmpty();

        allowed.Outcome.Should().Be(RelayOutcome.Queued);
        h.Zalo.SentMessages.Should().ContainSingle();

        // Nothing is persisted for a direction that is off: the message was never ours to carry.
        h.Repository.Messages.Should().ContainSingle()
            .Which.SourcePlatform.Should().Be(ChatPlatform.Viber);
    }

    // 4
    [Fact]
    public async Task Disabled_mapping_is_not_relayed_in_either_direction()
    {
        var h = new RelayTestHarness();
        var (_, zalo, viber, _) = h.AddBridgedTenant(enabled: false);

        var fromZalo = await h.RelayAsync(h.Inbound(zalo, "Minh", "Hello"));
        var fromViber = await h.RelayAsync(h.Inbound(viber, "Lan", "Chao"));

        fromZalo.Outcome.Should().Be(RelayOutcome.IgnoredMappingDisabled);
        fromViber.Outcome.Should().Be(RelayOutcome.IgnoredMappingDisabled);
        h.Zalo.SentMessages.Should().BeEmpty();
        h.Viber.SentMessages.Should().BeEmpty();
        h.Repository.Messages.Should().BeEmpty();
    }

    // 5
    [Fact]
    public async Task Duplicate_inbound_message_is_recorded_but_not_sent_again()
    {
        var h = new RelayTestHarness();
        var (_, zalo, _, _) = h.AddBridgedTenant();
        var message = h.Inbound(zalo, "Minh", "Hello", messageId: "zalo-1");

        var first = await h.RelayAsync(message);
        var second = await h.RelayAsync(message);

        first.Outcome.Should().Be(RelayOutcome.Queued);
        second.Outcome.Should().Be(RelayOutcome.IgnoredDuplicate);
        h.Viber.SentMessages.Should().ContainSingle();

        h.Repository.Messages.Select(m => m.Status).Should().Equal(
            BridgeMessageStatus.Sent, BridgeMessageStatus.IgnoredDuplicate);
    }

    // 6
    [Fact]
    public async Task Message_written_by_the_bridge_account_does_not_loop_back()
    {
        var h = new RelayTestHarness();
        var (_, zalo, viber, _) = h.AddBridgedTenant();

        await h.RelayAsync(h.Inbound(zalo, "Minh", "Hello"));
        h.Viber.SentMessages.Should().ContainSingle();

        // The relayed text now appears in the Viber window, authored by the bridge account.
        var echo = await h.RelayAsync(h.Inbound(viber, "BridgeViber", "[ZALO] Minh\nHello",
            sentByBridgeAccount: true));

        echo.Outcome.Should().Be(RelayOutcome.IgnoredOwnMessage);
        h.Zalo.SentMessages.Should().BeEmpty();
        h.Viber.SentMessages.Should().ContainSingle();
    }

    // 7
    [Fact]
    public async Task Transient_send_failure_is_retried_and_then_succeeds()
    {
        var h = new RelayTestHarness();
        var (_, zalo, _, _) = h.AddBridgedTenant();
        h.Viber.FailNextSends = 2;

        await h.RelayAsync(h.Inbound(zalo, "Minh", "Hello"));

        h.Viber.SentMessages.Should().ContainSingle().Which.Text.Should().Be("[ZALO] Minh\nHello");
        h.Viber.SendAttempts.Should().Be(3);

        var persisted = h.Repository.Messages.Single();
        persisted.Status.Should().Be(BridgeMessageStatus.Sent);
        persisted.RetryCount.Should().Be(2);
        persisted.Error.Should().BeNull();

        // Backoff must grow, otherwise a stuck window gets hammered.
        h.Delay.Delays.Should().Equal(h.Options.InitialRetryDelay, h.Options.InitialRetryDelay * 2);
    }

    // 8
    [Fact]
    public async Task Send_failing_past_the_attempt_limit_ends_as_Failed()
    {
        var h = new RelayTestHarness();
        var (_, zalo, _, _) = h.AddBridgedTenant();
        h.Viber.FailSendWithErrorCode = "WINDOW_NOT_FOUND";

        await h.RelayAsync(h.Inbound(zalo, "Minh", "Hello"));

        h.Viber.SentMessages.Should().BeEmpty();
        h.Viber.SendAttempts.Should().Be(h.Options.MaxSendAttempts);

        var persisted = h.Repository.Messages.Single();
        persisted.Status.Should().Be(BridgeMessageStatus.Failed);
        persisted.RetryCount.Should().Be(h.Options.MaxSendAttempts);
        persisted.Error.Should().Contain("WINDOW_NOT_FOUND");
    }

    // 9
    [Fact]
    public async Task Message_from_one_tenant_never_reaches_another_tenants_conversation()
    {
        var h = new RelayTestHarness();
        var a = h.AddBridgedTenant("A");
        var b = h.AddBridgedTenant("B");

        await h.RelayAsync(h.Inbound(a.Zalo, "Minh", "Hello"));

        var sent = h.Viber.SentMessages.Should().ContainSingle().Subject;
        sent.ExternalConversationId.Should().Be(a.Viber.ExternalConversationId);
        sent.ExternalConversationId.Should().NotBe(b.Viber.ExternalConversationId);

        var persisted = h.Repository.Messages.Single();
        persisted.TenantId.Should().Be(a.Tenant.Id);
        persisted.MappingId.Should().Be(a.Mapping.Id);
        persisted.DestinationConversationId.Should().Be(a.Viber.Id);
    }
}
