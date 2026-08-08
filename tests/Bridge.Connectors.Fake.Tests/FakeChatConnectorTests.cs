using Bridge.Connectors.Abstractions;
using Bridge.Domain;
using FluentAssertions;

namespace Bridge.Connectors.Fake.Tests;

public class FakeChatConnectorTests
{
    private static IncomingChatMessage Inbound(string text) => new(
        ChatPlatform.Zalo, "conv-1", "Nhóm CSKH", "msg-1", "sender-1", "Minh",
        SentByBridgeAccount: false, ChatMessageType.Text, text, DateTimeOffset.UtcNow);

    [Fact]
    public async Task Injected_conversations_come_back_from_GetConversationsAsync()
    {
        var connector = new FakeChatConnector(ChatPlatform.Zalo);
        connector.AddConversation("conv-1", "Nhóm CSKH");

        var conversations = await connector.GetConversationsAsync(CancellationToken.None);

        conversations.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new
            {
                Platform = ChatPlatform.Zalo,
                ExternalConversationId = "conv-1",
                DisplayName = "Nhóm CSKH"
            });
    }

    [Fact]
    public async Task SendTextAsync_succeeds_and_captures_the_outbound_message()
    {
        var connector = new FakeChatConnector(ChatPlatform.Viber);
        var request = new SendTextRequest("conv-2", "Nhóm CSKH", "[ZALO] Minh\nHello");

        var result = await connector.SendTextAsync(request, CancellationToken.None);

        result.Success.Should().BeTrue();
        result.ExternalMessageId.Should().NotBeNullOrWhiteSpace();
        connector.SentMessages.Should().ContainSingle().Which.Should().Be(request);
    }

    [Fact]
    public async Task Injected_send_failure_is_reported_and_nothing_is_captured()
    {
        var connector = new FakeChatConnector(ChatPlatform.Viber) { FailSendWithErrorCode = "WINDOW_NOT_FOUND" };

        var result = await connector.SendTextAsync(
            new SendTextRequest("conv-2", "Nhóm CSKH", "Hello"), CancellationToken.None);

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("WINDOW_NOT_FOUND");
        connector.SentMessages.Should().BeEmpty();
    }

    [Fact]
    public async Task WatchMessagesAsync_yields_injected_inbound_messages_in_order()
    {
        var connector = new FakeChatConnector(ChatPlatform.Zalo);
        connector.InjectInbound(Inbound("first"));
        connector.InjectInbound(Inbound("second"));
        connector.CompleteInbound();

        var received = new List<string>();
        await foreach (var message in connector.WatchMessagesAsync(CancellationToken.None))
            received.Add(message.Text);

        received.Should().Equal("first", "second");
    }

    [Fact]
    public async Task GetHealthAsync_reflects_the_configured_state()
    {
        var connector = new FakeChatConnector(ChatPlatform.Zalo) { State = ConnectorState.LoggedOut };

        var health = await connector.GetHealthAsync(CancellationToken.None);

        health.State.Should().Be(ConnectorState.LoggedOut);
    }
}
