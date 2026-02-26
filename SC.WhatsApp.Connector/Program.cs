using Dapper;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SC.WhatsApp.Contracts;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace SC.WhatsApp.Connector;

internal class Program
{
    private static string _siteDb = string.Empty;

    static async Task Main(string[] args)
    {
        var config = new ConfigurationBuilder()
     .SetBasePath(AppContext.BaseDirectory)
     .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
     .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
     .AddEnvironmentVariables()
     .Build();

        var siteId = config["Connector:SiteId"] ?? Environment.GetEnvironmentVariable("SITE_ID") ?? "SITE-DEV";
        var cloudBaseUrl = config["Connector:CloudUrl"] ?? Environment.GetEnvironmentVariable("CLOUD_URL")
            ?? throw new InvalidOperationException("Connector:CloudUrl is required.");
        var sharedSecret = config["Connector:SharedSecret"] ?? Environment.GetEnvironmentVariable("CONNECTOR_SHARED_SECRET")
            ?? throw new InvalidOperationException("Connector:SharedSecret is required.");
        _siteDb = config.GetConnectionString("SiteDb")
            ?? throw new InvalidOperationException("ConnectionStrings:SiteDb is required.");

        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(sharedSecret);
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim("siteId", siteId)]),
            Expires = DateTime.UtcNow.AddHours(12),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        var jwt = tokenHandler.WriteToken(token);

        var hubUrl = $"{cloudBaseUrl.TrimEnd('/')}/hubs/connector";
        var connectorInstanceId = $"{Environment.MachineName}-{Guid.NewGuid():N}";

        var hello = new ConnectorHello(
            SiteId: siteId,
            ConnectorInstanceId: connectorInstanceId,
            Version: "1.0.0",
            Operations: ["ping", "auth.getIdentity", "auth.verifySecurity", "otp.create", "otp.verify", "finance.balance", "finance.age"]
        );

        var connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, options => options.AccessTokenProvider = () => Task.FromResult(jwt))
            .WithAutomaticReconnect()
            .Build();

        connection.On<ConnectorRequest>("Execute", async req =>
        {
            Console.WriteLine($"[Execute] {req.RequestId} {req.Operation}");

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
        });

        connection.Reconnected += async _ =>
        {
            await connection.InvokeAsync("Hello", hello);
        };

        var attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(0, 500)));
                await connection.StartAsync();
                await connection.InvokeAsync("Hello", hello);
                break;
            }
            catch
            {
                var delay = Math.Min(30, 2 * attempt);
                await Task.Delay(TimeSpan.FromSeconds(delay));
            }
        }

        await Task.Delay(Timeout.InfiniteTimeSpan);
    }

    private static async Task<object> DispatchAsync(string operation, object payload)
    {
        return operation switch
        {
            "ping" => new { message = "pong", atUtc = DateTime.UtcNow },
            "auth.getIdentity" => await AuthGetIdentityAsync(Deserialize<AuthGetIdentityRequest>(payload)),
            "auth.verifySecurity" => await VerifySecurityAsync(Deserialize<AuthVerifySecurityRequest>(payload)),
            "auth.sendOtp" => await CreateOtpAsync(Deserialize<OtpCreateRequest>(payload)),
            "otp.create" => await CreateOtpAsync(Deserialize<OtpCreateRequest>(payload)),
            "auth.verifyOtp" => await VerifyOtpAsync(Deserialize<OtpVerifyRequest>(payload)),
            "otp.verify" => await VerifyOtpAsync(Deserialize<OtpVerifyRequest>(payload)),
            "finance.balance" => await GetBalanceAsync(Deserialize<FinanceGetBalanceRequest>(payload)),
            "finance.age" => await GetAgeAsync(Deserialize<FinanceGetAgeSummaryRequest>(payload)),
            _ => throw new Exception($"Unknown operation '{operation}'.")
        };
    }

    private static T Deserialize<T>(object payload)
    {
        var json = JsonSerializer.Serialize(payload);
        return JsonSerializer.Deserialize<T>(json)!;
    }

    private static async Task<AuthGetIdentityResponse> AuthGetIdentityAsync(AuthGetIdentityRequest req)
    {
        const string sql = "dbo.usp_Identity_GetLinkedAccounts";
        using var conn = new SqlConnection(_siteDb);
        var rows = await conn.QueryAsync<AccountDto>(sql, new { req.FromNumber }, commandType: System.Data.CommandType.StoredProcedure);
        var accounts = rows.ToList();
        return new AuthGetIdentityResponse(accounts.Count > 0, accounts);
    }

    private static async Task<AuthVerifySecurityResponse> VerifySecurityAsync(AuthVerifySecurityRequest req)
    {
        const string sql = "dbo.usp_Auth_VerifySecurityAnswer";
        using var conn = new SqlConnection(_siteDb);
        var ok = await conn.ExecuteScalarAsync<int>(sql, new { req.FromNumber, QuestionField = req.QuestionField, Answer = req.Answer }, commandType: System.Data.CommandType.StoredProcedure);
        return new AuthVerifySecurityResponse(ok == 1);
    }

    private static async Task<OtpCreateResponse> CreateOtpAsync(OtpCreateRequest req)
    {
        const string sql = "dbo.usp_Otp_Create";
        using var conn = new SqlConnection(_siteDb);
        var result = await conn.QuerySingleAsync<OtpCreateResponse>(sql, new { req.FromNumber, req.CodeLength, req.ExpiresMinutes }, commandType: System.Data.CommandType.StoredProcedure);
        return result;
    }

    private static async Task<OtpVerifyResponse> VerifyOtpAsync(OtpVerifyRequest req)
    {
        const string sql = "dbo.usp_Otp_Verify";
        using var conn = new SqlConnection(_siteDb);
        var ok = await conn.ExecuteScalarAsync<int>(sql, new { req.FromNumber, req.OtpCode }, commandType: System.Data.CommandType.StoredProcedure);
        return new OtpVerifyResponse(ok == 1);
    }

    private static async Task<FinanceGetBalanceResponse> GetBalanceAsync(FinanceGetBalanceRequest req)
    {
        const string sql = "dbo.usp_Finance_GetBalance";
        using var conn = new SqlConnection(_siteDb);
        return await conn.QuerySingleAsync<FinanceGetBalanceResponse>(sql, new { req.CustomerCode, AsAtDate = req.AsAtDate }, commandType: System.Data.CommandType.StoredProcedure);
    }

    private static async Task<FinanceGetAgeSummaryResponse> GetAgeAsync(FinanceGetAgeSummaryRequest req)
    {
        const string sql = "dbo.usp_Finance_GetAgeSummary";
        using var conn = new SqlConnection(_siteDb);
        var buckets = (await conn.QueryAsync<AgeBucketDto>(sql, new { req.CustomerCode, AsAtDate = req.AsAtDate }, commandType: System.Data.CommandType.StoredProcedure)).ToList();
        return new FinanceGetAgeSummaryResponse(true, req.AsAtDate, buckets);
    }
}
