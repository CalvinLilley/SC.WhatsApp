namespace SC.WhatsApp.API
{
    using System.Collections.Concurrent;

    public interface IConnectorRegistry
    {
        void Register(string siteId, string connectionId, ConnectorHello hello);
        void Unregister(string connectionId);
        bool TryGetConnection(string siteId, out string connectionId);
    }

    public sealed class InMemoryConnectorRegistry : IConnectorRegistry
    {
        private readonly ConcurrentDictionary<string, (string SiteId, ConnectorHello Hello)> _byConn = new();
        private readonly ConcurrentDictionary<string, string> _bySite = new(); // siteId -> connId

        public void Register(string siteId, string connectionId, ConnectorHello hello)
        {
            _byConn[connectionId] = (siteId, hello);
            _bySite[siteId] = connectionId; // last one wins; later you can do multi-connector per site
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

}
