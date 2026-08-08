using Bridge.Connectors.Abstractions;
using Bridge.Domain;

namespace Bridge.Application.Abstractions;

/// <summary>
/// Looks a connector up by platform. The relay only ever asks for "the Viber one" — which concrete
/// implementation answers is decided in the composition root and nowhere else.
/// </summary>
public interface IChatConnectorRegistry
{
    IReadOnlyList<IChatConnector> All { get; }

    IChatConnector Get(ChatPlatform platform);

    bool TryGet(ChatPlatform platform, out IChatConnector connector);
}

public sealed class ChatConnectorRegistry : IChatConnectorRegistry
{
    private readonly Dictionary<ChatPlatform, IChatConnector> _byPlatform;

    public ChatConnectorRegistry(IEnumerable<IChatConnector> connectors)
    {
        All = connectors.ToArray();
        _byPlatform = All.ToDictionary(c => c.Platform);
    }

    public IReadOnlyList<IChatConnector> All { get; }

    public IChatConnector Get(ChatPlatform platform) =>
        _byPlatform.TryGetValue(platform, out var connector)
            ? connector
            : throw new InvalidOperationException($"No connector registered for platform {platform}.");

    public bool TryGet(ChatPlatform platform, out IChatConnector connector) =>
        _byPlatform.TryGetValue(platform, out connector!);
}
