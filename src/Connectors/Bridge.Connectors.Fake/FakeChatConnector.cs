using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Bridge.Connectors.Abstractions;
using Bridge.Domain;

namespace Bridge.Connectors.Fake;

/// <summary>
/// In-memory connector used to prove the whole bridge pipeline before any UI automation exists.
/// Tests inject inbound messages and read back whatever the pipeline tried to send.
/// </summary>
public sealed class FakeChatConnector : IChatConnector
{
    private readonly Channel<IncomingChatMessage> _inbound =
        Channel.CreateUnbounded<IncomingChatMessage>();

    private readonly ConcurrentDictionary<string, ChatConversation> _conversations = new();
    private readonly ConcurrentQueue<SendTextRequest> _sent = new();
    private int _sendAttempts;

    public FakeChatConnector(ChatPlatform platform) => Platform = platform;

    public ChatPlatform Platform { get; }

    public ConnectorState State { get; set; } = ConnectorState.Ready;

    /// <summary>When set, every send fails with this error code. Used to exercise retry paths.</summary>
    public string? FailSendWithErrorCode { get; set; }

    /// <summary>
    /// Number of upcoming sends that should fail before the connector recovers. Models a transient
    /// desktop glitch — the window was busy, the click landed nowhere — which is the failure the retry
    /// policy exists for, as opposed to the permanent one <see cref="FailSendWithErrorCode"/> models.
    /// </summary>
    public int FailNextSends { get; set; }

    public int SendAttempts => _sendAttempts;

    public IReadOnlyCollection<SendTextRequest> SentMessages => _sent.ToArray();

    public ChatConversation AddConversation(string externalConversationId, string displayName)
    {
        var conversation = new ChatConversation(
            Platform, externalConversationId, displayName, Fingerprint: null, IsActive: true);
        _conversations[externalConversationId] = conversation;
        return conversation;
    }

    public void InjectInbound(IncomingChatMessage message) => _inbound.Writer.TryWrite(message);

    public void CompleteInbound() => _inbound.Writer.TryComplete();

    public Task<IReadOnlyList<ChatConversation>> GetConversationsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ChatConversation>>(_conversations.Values.ToArray());

    public Task<SendResult> SendTextAsync(SendTextRequest request, CancellationToken ct)
    {
        Interlocked.Increment(ref _sendAttempts);

        if (FailSendWithErrorCode is { } errorCode)
            return Task.FromResult(SendResult.Fail(errorCode, "Injected failure"));

        if (FailNextSends > 0)
        {
            FailNextSends--;
            return Task.FromResult(SendResult.Fail("TRANSIENT", "Injected transient failure"));
        }

        _sent.Enqueue(request);
        return Task.FromResult(SendResult.Ok(Guid.NewGuid().ToString("N")));
    }

    public async IAsyncEnumerable<IncomingChatMessage> WatchMessagesAsync(
        [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var message in _inbound.Reader.ReadAllAsync(ct))
            yield return message;
    }

    public Task<ConnectorHealth> GetHealthAsync(CancellationToken ct) =>
        Task.FromResult(new ConnectorHealth(State, "fake connector", DateTimeOffset.UtcNow));
}
