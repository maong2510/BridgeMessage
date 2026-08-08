using Bridge.Connectors.Abstractions;
using Bridge.Domain;

namespace Bridge.Application.Relay;

public interface IMessageFormatter
{
    /// <summary>Renders the text that will actually be typed into the destination conversation.</summary>
    string Format(IncomingChatMessage message);

    /// <summary>
    /// Collapses whitespace differences so that "the same message" compares equal across platforms.
    /// Zalo and Viber do not agree on line endings or trailing spaces when a message is read back.
    /// </summary>
    static string Normalize(string text) =>
        text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
}

public sealed class MessageFormatter(RelayOptions options) : IMessageFormatter
{
    public string Format(IncomingChatMessage message)
    {
        var header = $"[{Label(message.Platform)}] {message.SenderName.Trim()}";

        if (options.IncludeTimestamp)
        {
            header += $" - {message.Timestamp.ToLocalTime():HH\\:mm}";
        }

        return $"{header}\n{IMessageFormatter.Normalize(message.Text)}";
    }

    private static string Label(ChatPlatform platform) => platform switch
    {
        ChatPlatform.Zalo => "ZALO",
        ChatPlatform.Viber => "VIBER",
        _ => platform.ToString().ToUpperInvariant()
    };
}
