using Microsoft.AspNetCore.SignalR.Client;
using System.Text.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace SC.WhatsApp.Connector
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            var siteId = Environment.GetEnvironmentVariable("SITE_ID") ?? "SITE-DEV";
            var cloudBaseUrl = Environment.GetEnvironmentVariable("CLOUD_URL")
                ?? "https://uncivilized-kellie-undegenerating.ngrok-free.dev";

            // Must match cloud config (>= 32 bytes for HS256)
            var sharedSecret = Environment.GetEnvironmentVariable("CONNECTOR_SHARED_SECRET")
                ?? "super-secret-dev-key-32-bytes-min!!";

            // JWT token with siteId claim
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(sharedSecret);

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(new[]
                {
                    new Claim("siteId", siteId)
                }),
                Expires = DateTime.UtcNow.AddHours(12),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(key),
                    SecurityAlgorithms.HmacSha256Signature)
            };

            var token = tokenHandler.CreateToken(tokenDescriptor);
            var jwt = tokenHandler.WriteToken(token);

            var hubUrl = $"{cloudBaseUrl.TrimEnd('/')}/hubs/connector";
            var connectorInstanceId = $"{Environment.MachineName}-{Guid.NewGuid():N}";

            Console.WriteLine("Starting connector...");
            Console.WriteLine($"SiteId: {siteId}");
            Console.WriteLine($"HubUrl: {hubUrl}");
            Console.WriteLine($"InstanceId: {connectorInstanceId}");

            var hello = new ConnectorHello(
                SiteId: siteId,
                ConnectorInstanceId: connectorInstanceId,
                Version: "1.0.0",
                Operations: new[]
                {
                    "ping",
                    "auth.getIdentity",
                    "auth.verifySecurity",
                    "auth.sendOtp",
                    "auth.verifyOtp",
                    "finance.balance",
                    "finance.age"
                }
            );

            var connection = new HubConnectionBuilder()
                .WithUrl(hubUrl, options =>
                {
                    options.AccessTokenProvider = () => Task.FromResult(jwt);
                })
                .WithAutomaticReconnect()
                .Build();

            // Cloud -> Connector: Execute
            connection.On<ConnectorRequest>("Execute", async req =>
            {
                Console.WriteLine($"[Execute] RequestId={req.RequestId} Operation={req.Operation} SiteId={req.SiteId}");
                Console.WriteLine($"Payload: {JsonSerializer.Serialize(req.Payload)}");

                ConnectorResponse resp;
                try
                {
                    var result = await DispatchAsync(req.Operation, req.Payload);
                    resp = new ConnectorResponse(req.RequestId, true, result, null);
                }
                catch (Exception ex)
                {
                    resp = new ConnectorResponse(req.RequestId, false, null, ex.Message);
                }

                await connection.InvokeAsync("Respond", resp);
                Console.WriteLine($"[Respond] RequestId={req.RequestId} Ok={resp.Ok}");
            });

            connection.Reconnecting += error =>
            {
                Console.WriteLine($"Reconnecting... {error?.Message}");
                return Task.CompletedTask;
            };

            // IMPORTANT: re-send Hello after reconnect so cloud re-registers you
            connection.Reconnected += async connId =>
            {
                Console.WriteLine($"Reconnected. ConnectionId={connId}");

                try
                {
                    await connection.InvokeAsync("Hello", hello);
                    Console.WriteLine("Hello re-sent after reconnect.");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Failed to re-send Hello: {ex.Message}");
                }
            };

            connection.Closed += error =>
            {
                Console.WriteLine($"Closed. {error?.Message}");
                return Task.CompletedTask;
            };

            // Connect + Hello with retry/backoff (handles cloud/ngrok not ready yet)
            var attempt = 0;
            const int maxDelaySeconds = 30;

            while (true)
            {
                attempt++;
                try
                {
                    // small jitter so multiple connectors don't stampede
                    await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500)));

                    Console.WriteLine($"Connecting to cloud hub (attempt {attempt})...");

                    await connection.StartAsync();
                    Console.WriteLine("Connected to cloud hub.");

                    await connection.InvokeAsync("Hello", hello);
                    Console.WriteLine("Hello sent. Connector is online.");

                    break; // success
                }
                catch (Exception ex)
                {
                    var delay = Math.Min(maxDelaySeconds, 2 * attempt);
                    Console.WriteLine($"Connect/Hello failed: {ex.Message}");
                    Console.WriteLine($"Retrying in {delay}s...");
                    await Task.Delay(TimeSpan.FromSeconds(delay));
                }
            }

            Console.WriteLine("Press Ctrl+C to stop.");
            await Task.Delay(Timeout.InfiniteTimeSpan);
        }

        // ---- STUB DISPATCHER (replace with SYSPRO calls later) ----
        private static Task<object> DispatchAsync(string operation, object payload)
        {
            return operation switch
            {
                "ping" => Task.FromResult<object>(new { message = "pong", atUtc = DateTime.UtcNow }),

                "auth.getIdentity" => Task.FromResult<object>(new
                {
                    isLinked = true,
                    accounts = new[]
                    {
                        new { customerCode = "ABC001", customerName = "Acme Pty", siteKey = "LIVE" },
                        new { customerCode = "XYZ123", customerName = "Acme Farms", siteKey = "LIVE" }
                    },
                    otpTargets = new[]
                    {
                        new { type = "email", masked = "m***@domain.com", targetId = "primary" }
                    }
                }),

                "auth.verifySecurity" => Task.FromResult<object>(new { ok = true }),
                "auth.sendOtp" => Task.FromResult<object>(new { ok = true, sentToMasked = "m***@domain.com", otpExpiresInSeconds = 600 }),
                "auth.verifyOtp" => Task.FromResult<object>(new { ok = true, otpTrustDays = 30 }),

                "finance.balance" => Task.FromResult<object>(new { ok = true, balance = 1234.56m, currency = "ZAR", asAt = DateTime.UtcNow }),
                "finance.age" => Task.FromResult<object>(new
                {
                    ok = true,
                    asAt = DateTime.UtcNow,
                    buckets = new[]
                    {
                        new { name = "Current", amount = 100m },
                        new { name = "30", amount = 200m },
                        new { name = "60", amount = 300m },
                        new { name = "90+", amount = 400m }
                    }
                }),

                _ => throw new Exception($"Unknown operation '{operation}'.")
            };
        }
    }

    // Contracts (keep here for now; later move to shared project)
    public sealed record ConnectorRequest(string RequestId, string Operation, string SiteId, object Payload);
    public sealed record ConnectorResponse(string RequestId, bool Ok, object? Result = null, string? Error = null);
    public sealed record ConnectorHello(string SiteId, string ConnectorInstanceId, string Version, string[] Operations);
}
