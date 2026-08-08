using Bridge.Application.Abstractions;
using Bridge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bridge.Infrastructure;

public sealed class EfBridgeRepository(BridgeDbContext db) : IBridgeRepository
{
    public async Task<Conversation?> FindConversationAsync(
        ChatPlatform platform, string? externalConversationId, string? fingerprint, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(externalConversationId))
        {
            var byId = await db.Conversations.FirstOrDefaultAsync(
                c => c.Platform == platform && c.ExternalConversationId == externalConversationId, ct);

            if (byId is not null)
            {
                return byId;
            }
        }

        if (string.IsNullOrWhiteSpace(fingerprint))
        {
            return null;
        }

        // Fallback path for connectors that only expose a window title. Matching on DisplayName too
        // keeps a conversation resolvable before anyone has computed a fingerprint for it.
        return await db.Conversations.FirstOrDefaultAsync(
            c => c.Platform == platform && (c.Fingerprint == fingerprint || c.DisplayName == fingerprint), ct);
    }

    public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken ct) =>
        db.Conversations.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<BridgeMapping?> FindMappingForConversationAsync(Conversation conversation, CancellationToken ct) =>
        conversation.Platform == ChatPlatform.Zalo
            ? db.BridgeMappings.FirstOrDefaultAsync(m => m.ZaloConversationId == conversation.Id, ct)
            : db.BridgeMappings.FirstOrDefaultAsync(m => m.ViberConversationId == conversation.Id, ct);

    public async Task AddMessageAsync(BridgeMessage message, CancellationToken ct)
    {
        db.BridgeMessages.Add(message);
        await db.SaveChangesAsync(ct);
    }

    public Task<BridgeMessage?> GetMessageAsync(Guid id, CancellationToken ct) =>
        db.BridgeMessages.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task UpdateMessageAsync(BridgeMessage message, CancellationToken ct)
    {
        db.BridgeMessages.Update(message);
        await db.SaveChangesAsync(ct);
    }
}
