using Bridge.Application.Relay;
using Bridge.Connectors.Abstractions;
using Bridge.Domain;
using FluentAssertions;

namespace Bridge.Application.Tests;

public class MessageFormatterTests
{
    private static IncomingChatMessage Message(string text, ChatPlatform platform = ChatPlatform.Zalo) =>
        new(platform, "conv-1", "Group", "m1", "minh", "Minh", false, ChatMessageType.Text, text,
            new DateTimeOffset(2026, 8, 8, 17, 23, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(ChatPlatform.Zalo, "[ZALO] Minh\nHello")]
    [InlineData(ChatPlatform.Viber, "[VIBER] Minh\nHello")]
    public void Formats_header_and_body_without_a_timestamp_by_default(ChatPlatform platform, string expected)
    {
        var formatter = new MessageFormatter(new RelayOptions());

        formatter.Format(Message("Hello", platform)).Should().Be(expected);
    }

    [Fact]
    public void Appends_local_time_when_the_option_is_on()
    {
        var formatter = new MessageFormatter(new RelayOptions { IncludeTimestamp = true });

        formatter.Format(Message("Hello")).Should().MatchRegex(@"^\[ZALO\] Minh - \d{2}:\d{2}\nHello$");
    }

    [Fact]
    public void Normalises_line_endings_and_trailing_whitespace()
    {
        var formatter = new MessageFormatter(new RelayOptions());

        formatter.Format(Message("  dong 1\r\ndong 2  \r\n")).Should().Be("[ZALO] Minh\ndong 1\ndong 2");
    }
}
