using SC.WhatsApp.Data.Models;

namespace SC.WhatsApp.Data.Repositories;

public interface IWhatsAppLineRepository
{
    Task<WhatsAppLine?> GetAsync(string phoneNumberId, CancellationToken ct = default);
    Task<IReadOnlyList<Feature>> GetMenuAsync(string phoneNumberId, CancellationToken ct = default);
    Task<string?> GetOperationNameAsync(string phoneNumberId, string featureCode, CancellationToken ct = default);
}

public interface ISessionRepository
{
    Task<UserSession> GetOrCreateAsync(string phoneNumberId, string fromNumber, CancellationToken ct = default);
    Task SetAuthenticatedAsync(long sessionId, DateTime authenticatedUntilUtc, string authState, CancellationToken ct = default);
    Task SetActiveAccountAsync(long sessionId, string customerCode, string? siteKey, string authState, CancellationToken ct = default);
    Task SetStateAsync(long sessionId, string authState, CancellationToken ct = default);
    Task IncrementFailureAsync(long sessionId, DateTime? lockUntilUtc, CancellationToken ct = default);
    Task SetOtpTrustedUntilAsync(long sessionId, DateTime? otpTrustedUntilUtc, CancellationToken ct = default);
    Task ClearAsync(long sessionId, CancellationToken ct = default);
}

public interface ISessionAccountRepository
{
    Task ReplaceAsync(long sessionId, IReadOnlyList<UserSessionAccount> accounts, CancellationToken ct = default);
    Task<IReadOnlyList<UserSessionAccount>> ListAsync(long sessionId, CancellationToken ct = default);
}

public interface IMessageLogRepository
{
    Task<bool> ExistsByProviderMessageIdAsync(string provider, string providerMessageId, CancellationToken ct = default);
    Task<long> InsertAsync(MessageLog log, CancellationToken ct = default);
}

public interface IAuthAuditRepository
{
    Task InsertAsync(AuthAudit audit, CancellationToken ct = default);
}
