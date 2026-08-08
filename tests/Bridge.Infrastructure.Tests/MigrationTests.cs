using Bridge.Domain;
using Bridge.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Bridge.Infrastructure.Tests;

/// <summary>Each test gets its own throwaway SQLite file so migrations run against real DDL, not an in-memory shim.</summary>
public sealed class SqliteFixture : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"bridge-test-{Guid.NewGuid():N}.db");

    public BridgeDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<BridgeDbContext>()
            .UseSqlite($"Data Source={_path}")
            .Options;

        return new BridgeDbContext(options);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_path)) File.Delete(_path);
    }
}

public class MigrationTests
{
    [Fact]
    public async Task Migrations_create_all_four_phase0_tables()
    {
        using var fixture = new SqliteFixture();
        await using var db = fixture.CreateContext();

        await db.Database.MigrateAsync();

        var applied = await db.Database.GetAppliedMigrationsAsync();
        applied.Should().NotBeEmpty();

        (await db.Tenants.CountAsync()).Should().Be(0);
        (await db.Conversations.CountAsync()).Should().Be(0);
        (await db.BridgeMappings.CountAsync()).Should().Be(0);
        (await db.BridgeMessages.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Tenant_code_is_unique()
    {
        using var fixture = new SqliteFixture();
        await using var db = fixture.CreateContext();
        await db.Database.MigrateAsync();

        db.Tenants.Add(new Tenant { Code = "ACME", Name = "Acme" });
        await db.SaveChangesAsync();

        db.Tenants.Add(new Tenant { Code = "ACME", Name = "Acme dup" });

        var act = () => db.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Round_trips_a_bridge_message_with_all_enum_columns()
    {
        using var fixture = new SqliteFixture();
        await using var db = fixture.CreateContext();
        await db.Database.MigrateAsync();

        var message = new BridgeMessage
        {
            TenantId = Guid.NewGuid(),
            MappingId = Guid.NewGuid(),
            SourcePlatform = ChatPlatform.Zalo,
            SourceConversationId = Guid.NewGuid(),
            SenderName = "Minh",
            Text = "Hello",
            Timestamp = DateTimeOffset.UtcNow,
            DestinationPlatform = ChatPlatform.Viber,
            DestinationConversationId = Guid.NewGuid(),
            Status = BridgeMessageStatus.Sent
        };
        db.BridgeMessages.Add(message);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var loaded = await db.BridgeMessages.SingleAsync();
        loaded.SourcePlatform.Should().Be(ChatPlatform.Zalo);
        loaded.DestinationPlatform.Should().Be(ChatPlatform.Viber);
        loaded.Status.Should().Be(BridgeMessageStatus.Sent);
        loaded.Text.Should().Be("Hello");
    }
}
