using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bridge.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Bridge";

    public static IServiceCollection AddBridgeInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? "Data Source=data/bridge.db";

        services.AddDbContext<BridgeDbContext>(options => options.UseSqlite(connectionString));
        return services;
    }
}
