using Bridge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bridge.Infrastructure;

public sealed record DemoData(Guid TenantId, Conversation Zalo, Conversation Viber, BridgeMapping Mapping);

/// <summary>
/// One tenant, one claimed Zalo group, one claimed Viber group, one two-way mapping. This is what
/// makes the fake bridge demo runnable before the claim UI exists in Phase 2 — the conversations are
/// inserted already claimed, which is exactly the state the claim flow will later produce.
/// </summary>
public sealed class DemoSeeder(BridgeDbContext db)
{
    public const string TenantCode = "DEMO";
    public const string ZaloExternalId = "zalo-demo-group";
    public const string ViberExternalId = "viber-demo-group";
    public const string ZaloDisplayName = "Demo Zalo Group";
    public const string ViberDisplayName = "Demo Viber Group";

    public async Task<DemoData> EnsureSeededAsync(CancellationToken ct)
    {
        await db.Database.MigrateAsync(ct);

        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Code == TenantCode, ct);
        if (tenant is null)
        {
            tenant = new Tenant { Code = TenantCode, Name = "Demo Tenant" };
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync(ct);
        }

        var zalo = await EnsureConversationAsync(tenant.Id, ChatPlatform.Zalo, ZaloExternalId, ZaloDisplayName, ct);
        var viber = await EnsureConversationAsync(tenant.Id, ChatPlatform.Viber, ViberExternalId, ViberDisplayName, ct);

        var mapping = await db.BridgeMappings.FirstOrDefaultAsync(
            m => m.ZaloConversationId == zalo.Id && m.ViberConversationId == viber.Id, ct);

        if (mapping is null)
        {
            mapping = new BridgeMapping
            {
                TenantId = tenant.Id,
                ZaloConversationId = zalo.Id,
                ViberConversationId = viber.Id
            };
            db.BridgeMappings.Add(mapping);
            await db.SaveChangesAsync(ct);
        }

        return new DemoData(tenant.Id, zalo, viber, mapping);
    }

    private async Task<Conversation> EnsureConversationAsync(
        Guid tenantId, ChatPlatform platform, string externalId, string displayName, CancellationToken ct)
    {
        var conversation = await db.Conversations.FirstOrDefaultAsync(
            c => c.Platform == platform && c.ExternalConversationId == externalId, ct);

        if (conversation is not null)
        {
            return conversation;
        }

        conversation = new Conversation
        {
            TenantId = tenantId,
            Platform = platform,
            ExternalConversationId = externalId,
            DisplayName = displayName,
            ClaimStatus = ClaimStatus.Claimed,
            ClaimedAt = DateTimeOffset.UtcNow,
            LastSeenAt = DateTimeOffset.UtcNow
        };

        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(ct);
        return conversation;
    }
}
