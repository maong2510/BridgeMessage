using Bridge.Domain;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Bridge.Infrastructure.Tests;

/// <summary>
/// The router tests run against an in-memory store, so these cover the part that store cannot prove:
/// that the real EF queries resolve identity and mappings the same way.
/// </summary>
public class BridgeRepositoryTests
{
    [Fact]
    public async Task Seeds_one_tenant_two_claimed_conversations_and_a_two_way_mapping()
    {
        using var fixture = new SqliteFixture();
        await using var db = fixture.CreateContext();

        var demo = await new DemoSeeder(db).EnsureSeededAsync(CancellationToken.None);

        demo.Zalo.ClaimStatus.Should().Be(ClaimStatus.Claimed);
        demo.Viber.ClaimStatus.Should().Be(ClaimStatus.Claimed);
        demo.Zalo.TenantId.Should().Be(demo.TenantId);
        demo.Mapping.SyncZaloToViber.Should().BeTrue();
        demo.Mapping.SyncViberToZalo.Should().BeTrue();

        // Running it twice must not create a second tenant: the demo script resets the DB but the
        // agent may also be restarted against an existing one.
        await new DemoSeeder(db).EnsureSeededAsync(CancellationToken.None);
        (await db.Tenants.CountAsync()).Should().Be(1);
        (await db.Conversations.CountAsync()).Should().Be(2);
        (await db.BridgeMappings.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Resolves_conversation_by_external_id_then_falls_back_to_display_name()
    {
        using var fixture = new SqliteFixture();
        await using var db = fixture.CreateContext();
        await new DemoSeeder(db).EnsureSeededAsync(CancellationToken.None);
        var repository = new EfBridgeRepository(db);

        var byId = await repository.FindConversationAsync(
            ChatPlatform.Zalo, DemoSeeder.ZaloExternalId, null, CancellationToken.None);
        var byName = await repository.FindConversationAsync(
            ChatPlatform.Zalo, null, DemoSeeder.ZaloDisplayName, CancellationToken.None);
        var wrongPlatform = await repository.FindConversationAsync(
            ChatPlatform.Viber, DemoSeeder.ZaloExternalId, null, CancellationToken.None);

        byId!.DisplayName.Should().Be(DemoSeeder.ZaloDisplayName);
        byName!.Id.Should().Be(byId.Id);
        wrongPlatform.Should().BeNull();
    }

    [Fact]
    public async Task Finds_the_mapping_from_either_side_and_persists_message_status_changes()
    {
        using var fixture = new SqliteFixture();
        await using var db = fixture.CreateContext();
        var demo = await new DemoSeeder(db).EnsureSeededAsync(CancellationToken.None);
        var repository = new EfBridgeRepository(db);

        var fromZalo = await repository.FindMappingForConversationAsync(demo.Zalo, CancellationToken.None);
        var fromViber = await repository.FindMappingForConversationAsync(demo.Viber, CancellationToken.None);
        fromZalo!.Id.Should().Be(demo.Mapping.Id);
        fromViber!.Id.Should().Be(demo.Mapping.Id);

        var message = new BridgeMessage
        {
            TenantId = demo.TenantId,
            MappingId = demo.Mapping.Id,
            SourcePlatform = ChatPlatform.Zalo,
            SourceConversationId = demo.Zalo.Id,
            SenderName = "Minh",
            Text = "[ZALO] Minh\nHello",
            Timestamp = DateTimeOffset.UtcNow,
            DestinationPlatform = ChatPlatform.Viber,
            DestinationConversationId = demo.Viber.Id
        };
        await repository.AddMessageAsync(message, CancellationToken.None);

        message.Status = BridgeMessageStatus.Sent;
        message.RetryCount = 1;
        await repository.UpdateMessageAsync(message, CancellationToken.None);
        db.ChangeTracker.Clear();

        var reloaded = await repository.GetMessageAsync(message.Id, CancellationToken.None);
        reloaded!.Status.Should().Be(BridgeMessageStatus.Sent);
        reloaded.RetryCount.Should().Be(1);
        reloaded.Text.Should().Be("[ZALO] Minh\nHello");
    }
}
