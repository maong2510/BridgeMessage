using Bridge.Application.Abstractions;
using Bridge.Domain;

namespace Bridge.Application.Tests.Support;

/// <summary>
/// Storage stand-in for router and sender tests. The EF implementation is covered separately against
/// a real SQLite file; keeping these tests off the database is what makes it cheap to assert every
/// branch of the routing decision table.
/// </summary>
internal sealed class InMemoryBridgeRepository : IBridgeRepository
{
    public List<Tenant> Tenants { get; } = [];
    public List<Conversation> Conversations { get; } = [];
    public List<BridgeMapping> Mappings { get; } = [];
    public List<BridgeMessage> Messages { get; } = [];

    public Task<Conversation?> FindConversationAsync(
        ChatPlatform platform, string? externalConversationId, string? fingerprint, CancellationToken ct)
    {
        var match = Conversations.FirstOrDefault(c =>
            c.Platform == platform
            && !string.IsNullOrWhiteSpace(externalConversationId)
            && c.ExternalConversationId == externalConversationId);

        match ??= Conversations.FirstOrDefault(c =>
            c.Platform == platform
            && !string.IsNullOrWhiteSpace(fingerprint)
            && (c.Fingerprint == fingerprint || c.DisplayName == fingerprint));

        return Task.FromResult(match);
    }

    public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Conversations.FirstOrDefault(c => c.Id == id));

    public Task<BridgeMapping?> FindMappingForConversationAsync(Conversation conversation, CancellationToken ct) =>
        Task.FromResult(conversation.Platform == ChatPlatform.Zalo
            ? Mappings.FirstOrDefault(m => m.ZaloConversationId == conversation.Id)
            : Mappings.FirstOrDefault(m => m.ViberConversationId == conversation.Id));

    public Task AddMessageAsync(BridgeMessage message, CancellationToken ct)
    {
        Messages.Add(message);
        return Task.CompletedTask;
    }

    public Task<BridgeMessage?> GetMessageAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Messages.FirstOrDefault(m => m.Id == id));

    public Task UpdateMessageAsync(BridgeMessage message, CancellationToken ct) => Task.CompletedTask;
}
