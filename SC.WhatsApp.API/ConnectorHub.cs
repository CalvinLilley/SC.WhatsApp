using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace SC.WhatsApp.API
{
    [Authorize]
    public sealed class ConnectorHub : Hub
    {
        private readonly IConnectorRegistry _registry;
        private readonly ILogger<ConnectorHub> _logger;
        private readonly IConnectorClient _client; // inject ConnectorClient

        public Task Respond(ConnectorResponse response)
            => _client.HandleResponseAsync(response);


        public ConnectorHub(IConnectorRegistry registry, IConnectorClient client, ILogger<ConnectorHub> logger)
        {
            _registry = registry;
            _client = client;
            _logger = logger;
        }

        public Task Hello(ConnectorHello hello)
        {
            var claimSiteId = Context.User?.FindFirst("siteId")?.Value;

            if (claimSiteId != hello.SiteId)
                throw new HubException("SiteId mismatch.");

            _registry.Register(hello.SiteId, Context.ConnectionId, hello);

            return Task.CompletedTask;
        }

        // Connector can optionally ping to keep-alive / health info
        public Task Heartbeat()
        {
            _logger.LogDebug("Heartbeat from {Conn}", Context.ConnectionId);
            return Task.CompletedTask;
        }

        public override Task OnDisconnectedAsync(Exception? exception)
        {
            _registry.Unregister(Context.ConnectionId);
            _logger.LogInformation("Connector disconnected: Conn={Conn}", Context.ConnectionId);
            return base.OnDisconnectedAsync(exception);
        }
    }

}
