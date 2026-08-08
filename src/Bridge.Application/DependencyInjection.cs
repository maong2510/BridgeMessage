using Bridge.Application.Abstractions;
using Bridge.Application.Relay;
using Microsoft.Extensions.DependencyInjection;

namespace Bridge.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the relay core. <see cref="IBridgeRepository"/> is intentionally not registered here —
    /// it comes from the infrastructure layer, which is what keeps this project free of storage
    /// concerns and lets the router be unit tested against an in-memory store.
    /// </summary>
    public static IServiceCollection AddBridgeApplication(
        this IServiceCollection services, RelayOptions? options = null)
    {
        services.AddSingleton(options ?? new RelayOptions());
        services.TryAddSingletonTimeProvider();

        services.AddSingleton<IRelayQueue>(_ => new RelayQueue());
        services.AddSingleton<IDeduplicator, Deduplicator>();
        services.AddSingleton<IMessageFormatter, MessageFormatter>();
        services.AddSingleton<IDelayProvider, TaskDelayProvider>();
        services.AddSingleton<IChatConnectorRegistry, ChatConnectorRegistry>();

        // Scoped: these hang off IBridgeRepository, which owns a short-lived DbContext.
        services.AddScoped<IBridgeMappingResolver, BridgeMappingResolver>();
        services.AddScoped<MessageRouter>();
        services.AddScoped<RelaySender>();

        return services;
    }

    private static void TryAddSingletonTimeProvider(this IServiceCollection services)
    {
        if (services.All(d => d.ServiceType != typeof(TimeProvider)))
        {
            services.AddSingleton(TimeProvider.System);
        }
    }
}
