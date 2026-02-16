using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using System.Text.Json;

namespace SC.WhatsApp.API
{
    public interface IConnectorClient
    {
        Task<T> CallAsync<T>(string siteId, string operation, object payload, TimeSpan timeout, CancellationToken ct = default);
        Task HandleResponseAsync(ConnectorResponse response);
    }

    public sealed class ConnectorClient : IConnectorClient
    {
        private readonly IHubContext<ConnectorHub> _hub;
        private readonly IConnectorRegistry _registry;
        private readonly ConcurrentDictionary<string, TaskCompletionSource<ConnectorResponse>> _pending = new();

        public ConnectorClient(IHubContext<ConnectorHub> hub, IConnectorRegistry registry)
        {
            _hub = hub;
            _registry = registry;
        }

        public async Task<T> CallAsync<T>(string siteId, string operation, object payload, TimeSpan timeout, CancellationToken ct = default)
        {
            if (!_registry.TryGetConnection(siteId, out var connId))
                throw new Exception($"No connector online for SiteId '{siteId}'.");

            var requestId = Guid.NewGuid().ToString("N");
            var tcs = new TaskCompletionSource<ConnectorResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[requestId] = tcs;

            try
            {
                var req = new ConnectorRequest(requestId, operation, siteId, payload);

                // call connector method "Execute" on that specific connection
                await _hub.Clients.Client(connId).SendAsync("Execute", req, ct);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeout);

                await using (cts.Token.Register(() => tcs.TrySetCanceled()))
                {
                    var resp = await tcs.Task;
                    if (!resp.Ok)
                        throw new Exception(resp.Error ?? "Connector call failed.");

                    // Convert resp.Result (object) to T
                    var json = JsonSerializer.Serialize(resp.Result);
                    return JsonSerializer.Deserialize<T>(json)!;
                }
            }
            finally
            {
                _pending.TryRemove(requestId, out _);
            }
        }

        public Task HandleResponseAsync(ConnectorResponse response)
        {
            if (_pending.TryGetValue(response.RequestId, out var tcs))
            {
                tcs.TrySetResult(response);
            }
            return Task.CompletedTask;
        }
    }

}
