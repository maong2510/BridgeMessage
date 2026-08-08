using Bridge.Domain;
using FluentAssertions;

namespace Bridge.Domain.Tests;

public class DomainDefaultsTests
{
    [Fact]
    public void Conversation_starts_unclaimed_and_unassigned_to_any_tenant()
    {
        var conversation = new Conversation();

        conversation.ClaimStatus.Should().Be(ClaimStatus.Unclaimed);
        conversation.TenantId.Should().BeNull();
        conversation.ClaimedAt.Should().BeNull();
        conversation.ClaimedBySetupSessionId.Should().BeNull();
    }

    [Fact]
    public void BridgeMessage_starts_pending_with_no_retries()
    {
        var message = new BridgeMessage();

        message.Status.Should().Be(BridgeMessageStatus.Pending);
        message.RetryCount.Should().Be(0);
        message.Error.Should().BeNull();
    }

    [Fact]
    public void BridgeMapping_defaults_to_enabled_in_both_directions()
    {
        var mapping = new BridgeMapping();

        mapping.Enabled.Should().BeTrue();
        mapping.SyncZaloToViber.Should().BeTrue();
        mapping.SyncViberToZalo.Should().BeTrue();
    }

    [Fact]
    public void Unclaimed_is_the_default_enum_value_so_uninitialised_rows_are_never_treated_as_claimed()
    {
        default(ClaimStatus).Should().Be(ClaimStatus.Unclaimed);
    }
}
