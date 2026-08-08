using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Bridge.Infrastructure;

/// <summary>Used only by `dotnet ef` at design time; the running app configures the context via DI.</summary>
public sealed class BridgeDbContextFactory : IDesignTimeDbContextFactory<BridgeDbContext>
{
    public BridgeDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<BridgeDbContext>()
            .UseSqlite("Data Source=data/bridge.db")
            .Options;

        return new BridgeDbContext(options);
    }
}
