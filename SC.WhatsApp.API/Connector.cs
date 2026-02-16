using SC.WhatsApp.Contracts;
using System.Collections.Concurrent;

namespace SC.WhatsApp.API;

public interface IConnectorRegistry
{
    void Register(string siteId, string connectionId, ConnectorHello hello);
    void Unregister(string connectionId);
    bool TryGetConnection(string siteId, out string connectionId);
}

public sealed class InMemoryConnectorRegistry : IConnectorRegistry
{
    private readonly ConcurrentDictionary<string, (string SiteId, ConnectorHello Hello)> _byConn = new();
    private readonly ConcurrentDictionary<string, string> _bySite = new();

    public void Register(string siteId, string connectionId, ConnectorHello hello)
    {
        _byConn[connectionId] = (siteId, hello);
        _bySite[siteId] = connectionId;
    }

    public void Unregister(string connectionId)
    {
        if (_byConn.TryRemove(connectionId, out var entry))
        {
            _bySite.TryRemove(entry.SiteId, out _);
        }
    }

    public bool TryGetConnection(string siteId, out string connectionId)
        => _bySite.TryGetValue(siteId, out connectionId!);
}
