using Dapper;
using SC.WhatsApp.Data.Models;
using System.Data;
using System.Text.Json;

namespace SC.WhatsApp.Data.Repositories;

public sealed class WhatsAppLineRepository : IWhatsAppLineRepository
{
    private readonly IDbConnectionFactory _factory;

    public WhatsAppLineRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<WhatsAppLine?> GetAsync(string phoneNumberId, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<WhatsAppLine>(
            new CommandDefinition("dbo.usp_WhatsAppLine_Get", new { PhoneNumberId = phoneNumberId }, commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<Feature>> GetMenuAsync(string phoneNumberId, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        var rows = await conn.QueryAsync<Feature>(
            new CommandDefinition("dbo.usp_WhatsAppLine_GetMenu", new { PhoneNumberId = phoneNumberId }, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<string?> GetOperationNameAsync(string phoneNumberId, string featureCode, CancellationToken ct = default)
    {
        const string sql = """
            SELECT TOP 1 OperationName
            FROM dbo.WhatsAppLineOperation
            WHERE PhoneNumberId = @PhoneNumberId
              AND FeatureCode = @FeatureCode
              AND IsActive = 1;
            """;

        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<string?>(
            new CommandDefinition(sql, new { PhoneNumberId = phoneNumberId, FeatureCode = featureCode }, cancellationToken: ct));
    }
}

public sealed class SessionRepository : ISessionRepository
{
    private readonly IDbConnectionFactory _factory;

    public SessionRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<UserSession> GetOrCreateAsync(string phoneNumberId, string fromNumber, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        return await conn.QuerySingleAsync<UserSession>(
            new CommandDefinition("dbo.usp_UserSession_GetOrCreate", new { PhoneNumberId = phoneNumberId, FromNumber = fromNumber }, commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task SetAuthenticatedAsync(long sessionId, DateTime authenticatedUntilUtc, string authState, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_UserSession_SetAuthenticated",
            new { SessionId = sessionId, AuthenticatedUntilUtc = authenticatedUntilUtc, AuthState = authState },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }

    public async Task SetActiveAccountAsync(long sessionId, string customerCode, string? siteKey, string authState, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_UserSession_SetActiveAccount",
            new { SessionId = sessionId, CustomerCode = customerCode, SiteKey = siteKey, AuthState = authState },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }

    public async Task SetStateAsync(long sessionId, string authState, CancellationToken ct = default)
    {
        const string sql = "UPDATE dbo.UserSession SET AuthState=@AuthState, LastSeenUtc=SYSUTCDATETIME() WHERE SessionId=@SessionId";
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new { SessionId = sessionId, AuthState = authState }, cancellationToken: ct));
    }

    public async Task IncrementFailureAsync(long sessionId, DateTime? lockUntilUtc, CancellationToken ct = default)
    {
        const string sql = """
            UPDATE dbo.UserSession
            SET FailedAuthAttempts = FailedAuthAttempts + 1,
                LockUntilUtc = @LockUntilUtc,
                LastSeenUtc = SYSUTCDATETIME()
            WHERE SessionId = @SessionId;
            """;
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new { SessionId = sessionId, LockUntilUtc = lockUntilUtc }, cancellationToken: ct));
    }

    public async Task SetOtpTrustedUntilAsync(long sessionId, DateTime? otpTrustedUntilUtc, CancellationToken ct = default)
    {
        const string sql = "UPDATE dbo.UserSession SET OtpTrustedUntilUtc=@OtpTrustedUntilUtc, LastSeenUtc=SYSUTCDATETIME() WHERE SessionId=@SessionId";
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new { SessionId = sessionId, OtpTrustedUntilUtc = otpTrustedUntilUtc }, cancellationToken: ct));
    }

    public async Task ClearAsync(long sessionId, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition("dbo.usp_UserSession_Clear", new { SessionId = sessionId }, commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }
}

public sealed class SessionAccountRepository : ISessionAccountRepository
{
    private readonly IDbConnectionFactory _factory;

    public SessionAccountRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task ReplaceAsync(long sessionId, IReadOnlyList<UserSessionAccount> accounts, CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(accounts.Select(a => new
        {
            a.CustomerCode,
            a.CustomerName,
            a.SiteKey,
            a.SortOrder
        }));

        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_UserSessionAccount_Replace",
            new { SessionId = sessionId, AccountsJson = payload },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<UserSessionAccount>> ListAsync(long sessionId, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        var rows = await conn.QueryAsync<UserSessionAccount>(new CommandDefinition(
            "dbo.usp_UserSessionAccount_List",
            new { SessionId = sessionId },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
        return rows.ToList();
    }
}

public sealed class MessageLogRepository : IMessageLogRepository
{
    private readonly IDbConnectionFactory _factory;

    public MessageLogRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task<bool> ExistsByProviderMessageIdAsync(string provider, string providerMessageId, CancellationToken ct = default)
    {
        const string sql = "SELECT COUNT(1) FROM dbo.MessageLog WHERE Provider=@Provider AND ProviderMessageId=@ProviderMessageId";
        using var conn = _factory.CreateConnection();
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Provider = provider, ProviderMessageId = providerMessageId }, cancellationToken: ct));
        return count > 0;
    }

    public async Task<long> InsertAsync(MessageLog log, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        return await conn.ExecuteScalarAsync<long>(new CommandDefinition(
            "dbo.usp_MessageLog_Insert",
            new
            {
                log.PhoneNumberId,
                log.FromNumber,
                log.Direction,
                log.Provider,
                log.ProviderMessageId,
                log.MessageType,
                log.BodyText,
                log.RawJson
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }
}

public sealed class AuthAuditRepository : IAuthAuditRepository
{
    private readonly IDbConnectionFactory _factory;

    public AuthAuditRepository(IDbConnectionFactory factory) => _factory = factory;

    public async Task InsertAsync(AuthAudit audit, CancellationToken ct = default)
    {
        using var conn = _factory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_AuthAudit_Insert",
            new
            {
                audit.PhoneNumberId,
                audit.FromNumber,
                audit.EventType,
                audit.Detail
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }
}
