using SC.WhatsApp.API;
using SC.WhatsApp.API.Core.Constants;
using SC.WhatsApp.Contracts;
using SC.WhatsApp.Data.Models;
using SC.WhatsApp.Data.Repositories;
using Solutus.WhatsApp.Api.Core.Models;

namespace Solutus.WhatsApp.Api.Core.Services;

public interface IBotOrchestrator
{
    Task<IReadOnlyList<OutboundMessage>> HandleAsync(InboundMessage msg, CancellationToken ct = default);
}

public sealed class BotOrchestrator : IBotOrchestrator
{
    private readonly IWhatsAppLineRepository _lineRepository;
    private readonly ISessionRepository _sessionRepository;
    private readonly ISessionAccountRepository _sessionAccountRepository;
    private readonly IMessageLogRepository _messageLogRepository;
    private readonly IAuthAuditRepository _authAuditRepository;
    private readonly IConnectorClient _connectorClient;

    public BotOrchestrator(
        IWhatsAppLineRepository lineRepository,
        ISessionRepository sessionRepository,
        ISessionAccountRepository sessionAccountRepository,
        IMessageLogRepository messageLogRepository,
        IAuthAuditRepository authAuditRepository,
        IConnectorClient connectorClient)
    {
        _lineRepository = lineRepository;
        _sessionRepository = sessionRepository;
        _sessionAccountRepository = sessionAccountRepository;
        _messageLogRepository = messageLogRepository;
        _authAuditRepository = authAuditRepository;
        _connectorClient = connectorClient;
    }

    public async Task<IReadOnlyList<OutboundMessage>> HandleAsync(InboundMessage msg, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        if (await _messageLogRepository.ExistsByProviderMessageIdAsync(msg.Provider, msg.ProviderMessageId, ct))
            return [];

        await _messageLogRepository.InsertAsync(new MessageLog
        {
            PhoneNumberId = msg.To,
            FromNumber = msg.From,
            Direction = Enums.MessageDirection.In,
            Provider = msg.Provider,
            ProviderMessageId = msg.ProviderMessageId,
            MessageType = msg.Type.ToString().ToUpperInvariant(),
            BodyText = msg.Text,
            RawJson = msg.RawJson
        }, ct);

        var line = await _lineRepository.GetAsync(msg.To, ct);

        if (line is null || !line.IsActive)
            return await BuildRepliesAsync(msg, "This line is not configured.", ct);

        var session = await _sessionRepository.GetOrCreateAsync(msg.To, msg.From, ct);
        var text = (msg.Text ?? string.Empty).Trim().ToLowerInvariant();

        if (session.LockUntilUtc.HasValue && session.LockUntilUtc.Value > now)
            return await BuildRepliesAsync(msg, $"Account locked. Try again at {session.LockUntilUtc:HH:mm} UTC.", ct);

        if (text == "logout")
        {
            await _sessionRepository.ClearAsync(session.SessionId, ct);
            await _authAuditRepository.InsertAsync(new AuthAudit { PhoneNumberId = msg.To, FromNumber = msg.From, EventType = "LOGOUT", Detail = null }, ct);
            return await BuildRepliesAsync(msg, "You have been logged out.", ct);
        }

        if (!line.AuthRequired)
            return await HandleAuthenticatedCommandsAsync(msg, line, session, text, ct);

        if (session.AuthenticatedUntilUtc > now && !string.IsNullOrWhiteSpace(session.ActiveCustomerCode))
            return await HandleAuthenticatedCommandsAsync(msg, line, session, text, ct);

        if ((session.AuthState ?? AuthStates.None) == AuthStates.AwaitSecurity)
            return await HandleSecurityStateAsync(msg, line, session, text, now, ct);

        if ((session.AuthState ?? AuthStates.None) == AuthStates.AwaitOtp)
            return await HandleOtpStateAsync(msg, line, session, text, now, ct);

        if ((session.AuthState ?? AuthStates.None) == AuthStates.AwaitAccountSelect)
            return await HandleAccountSelectionAsync(msg, line, session, text, now, ct);

        var identity = await _connectorClient.CallAsync<AuthGetIdentityResponse>(
            line.SiteId,
            "auth.getIdentity",
            new AuthGetIdentityRequest(msg.From),
            TimeSpan.FromSeconds(20),
            ct);

        if (!identity.IsLinked || identity.Accounts.Count == 0)
        {
            await _authAuditRepository.InsertAsync(new AuthAudit { PhoneNumberId = msg.To, FromNumber = msg.From, EventType = "AUTH_UNREGISTERED", Detail = null }, ct);
            return await BuildRepliesAsync(msg, "This number is not registered.", ct);
        }

        await _sessionAccountRepository.ReplaceAsync(session.SessionId,
            identity.Accounts.Select((a, idx) => new UserSessionAccount
            {
                SessionId = session.SessionId,
                CustomerCode = a.CustomerCode,
                CustomerName = a.CustomerName,
                SiteKey = a.SiteKey,
                SortOrder = idx + 1
            }).ToList(), ct);

        if (line.SecurityQuestionEnabled)
        {
            await _sessionRepository.SetStateAsync(session.SessionId, AuthStates.AwaitSecurity, ct);
            await _authAuditRepository.InsertAsync(new AuthAudit { PhoneNumberId = msg.To, FromNumber = msg.From, EventType = "AUTH_SECURITY_PROMPT", Detail = null }, ct);
            return await BuildRepliesAsync(msg, line.SecurityQuestionPrompt ?? "Please enter your security answer.", ct);
        }

        return await BeginOtpOrAccountSelectionAsync(msg, line, session, now, ct);
    }

    private async Task<IReadOnlyList<OutboundMessage>> HandleSecurityStateAsync(InboundMessage msg, WhatsAppLine line, UserSession session, string text, DateTime now, CancellationToken ct)
    {
        var verify = await _connectorClient.CallAsync<AuthVerifySecurityResponse>(
            line.SiteId,
            "auth.verifySecurity",
            new AuthVerifySecurityRequest(msg.From, line.SecurityQuestionField ?? "Pin", text),
            TimeSpan.FromSeconds(20),
            ct);

        if (!verify.Ok)
        {
            DateTime? lockUntil =  (session.FailedAuthAttempts + 1 >= 3) ? now.AddMinutes(10) : (DateTime?)null;
            await _sessionRepository.IncrementFailureAsync(session.SessionId, lockUntil, ct);
            await _authAuditRepository.InsertAsync(new AuthAudit { PhoneNumberId = msg.To, FromNumber = msg.From, EventType = "AUTH_SECURITY_FAIL", Detail = null }, ct);
            return await BuildRepliesAsync(msg, lockUntil.HasValue ? "Too many attempts. Locked for 10 minutes." : "Invalid answer. Try again.", ct);
        }

        await _authAuditRepository.InsertAsync(new AuthAudit { PhoneNumberId = msg.To, FromNumber = msg.From, EventType = "AUTH_SECURITY_OK", Detail = null }, ct);
        return await BeginOtpOrAccountSelectionAsync(msg, line, session, now, ct);
    }

    private async Task<IReadOnlyList<OutboundMessage>> HandleOtpStateAsync(InboundMessage msg, WhatsAppLine line, UserSession session, string text, DateTime now, CancellationToken ct)
    {
        var verify = await _connectorClient.CallAsync<OtpVerifyResponse>(
            line.SiteId,
            "otp.verify",
            new OtpVerifyRequest(msg.From, text),
            TimeSpan.FromSeconds(20),
            ct);

        if (!verify.Ok)
            return await BuildRepliesAsync(msg, "Invalid OTP. Try again.", ct);

        if (line.OtpTrustDays > 0)
            await _sessionRepository.SetOtpTrustedUntilAsync(session.SessionId, now.AddDays(line.OtpTrustDays), ct);

        await _authAuditRepository.InsertAsync(new AuthAudit { PhoneNumberId = msg.To, FromNumber = msg.From, EventType = "AUTH_OTP_OK", Detail = null }, ct);
        return await PromptAccountSelectionAsync(msg, line, session, now, ct);
    }

    private async Task<IReadOnlyList<OutboundMessage>> HandleAccountSelectionAsync(InboundMessage msg, WhatsAppLine line, UserSession session, string text, DateTime now, CancellationToken ct)
    {
        var accounts = await _sessionAccountRepository.ListAsync(session.SessionId, ct);
        if (!int.TryParse(text, out var selectedIndex) || selectedIndex < 1 || selectedIndex > accounts.Count)
            return await BuildRepliesAsync(msg, "Select a valid account number.", ct);

        var selected = accounts[selectedIndex - 1];
        await _sessionRepository.SetActiveAccountAsync(session.SessionId, selected.CustomerCode, selected.SiteKey, AuthStates.Authenticated, ct);
        await _sessionRepository.SetAuthenticatedAsync(session.SessionId, now.AddMinutes(line.SessionTtlMinutes), AuthStates.Authenticated, ct);

        await _authAuditRepository.InsertAsync(new AuthAudit { PhoneNumberId = msg.To, FromNumber = msg.From, EventType = "AUTH_OK", Detail = selected.CustomerCode }, ct);

        var menu = await BuildMenuTextAsync(line.PhoneNumberId, ct);
        return await BuildRepliesAsync(msg, $"Authenticated. Active customer: {selected.CustomerCode}\n{menu}", ct);
    }

    private async Task<IReadOnlyList<OutboundMessage>> BeginOtpOrAccountSelectionAsync(InboundMessage msg, WhatsAppLine line, UserSession session, DateTime now, CancellationToken ct)
    {
        if (line.OtpEnabled && (!session.OtpTrustedUntilUtc.HasValue || session.OtpTrustedUntilUtc <= now))
        {
            var otp = await _connectorClient.CallAsync<OtpCreateResponse>(
                line.SiteId,
                "otp.create",
                new OtpCreateRequest(msg.From, 6, line.OtpCodeExpiryMinutes),
                TimeSpan.FromSeconds(20),
                ct);

            await _sessionRepository.SetStateAsync(session.SessionId, AuthStates.AwaitOtp, ct);
            await _authAuditRepository.InsertAsync(new AuthAudit { PhoneNumberId = msg.To, FromNumber = msg.From, EventType = "AUTH_OTP_SENT", Detail = otp.EmailMasked }, ct);
            return await BuildRepliesAsync(msg, $"OTP sent to {otp.EmailMasked}. Enter OTP to continue.", ct);
        }

        return await PromptAccountSelectionAsync(msg, line, session, now, ct);
    }

    private async Task<IReadOnlyList<OutboundMessage>> PromptAccountSelectionAsync(InboundMessage msg, WhatsAppLine line, UserSession session, DateTime now, CancellationToken ct)
    {
        var accounts = await _sessionAccountRepository.ListAsync(session.SessionId, ct);
        if (accounts.Count == 1)
        {
            var account = accounts[0];
            await _sessionRepository.SetActiveAccountAsync(session.SessionId, account.CustomerCode, account.SiteKey, AuthStates.Authenticated, ct);
            await _sessionRepository.SetAuthenticatedAsync(session.SessionId, now.AddMinutes(line.SessionTtlMinutes), AuthStates.Authenticated, ct);
            var menu = await BuildMenuTextAsync(line.PhoneNumberId, ct);
            return await BuildRepliesAsync(msg, $"Authenticated. Active customer: {account.CustomerCode}\n{menu}", ct);
        }

        await _sessionRepository.SetStateAsync(session.SessionId, AuthStates.AwaitAccountSelect, ct);

        var prompt = "Select account:\n" + string.Join("\n", accounts.Select((a, i) => $"{i + 1}. {a.CustomerCode} - {a.CustomerName}"));
        return await BuildRepliesAsync(msg, prompt, ct);
    }

    private async Task<IReadOnlyList<OutboundMessage>> HandleAuthenticatedCommandsAsync(InboundMessage msg, WhatsAppLine line, UserSession session, string text, CancellationToken ct)
    {
        if (text == "menu")
            return await BuildRepliesAsync(msg, await BuildMenuTextAsync(line.PhoneNumberId, ct), ct);

        if (text == "change customer")
        {
            await _sessionRepository.SetStateAsync(session.SessionId, AuthStates.AwaitAccountSelect, ct);
            return await PromptAccountSelectionAsync(msg, line, session, DateTime.UtcNow, ct);
        }

        if (text == "balance")
        {
            var operation = await _lineRepository.GetOperationNameAsync(line.PhoneNumberId, "BALANCE", ct) ?? "finance.balance";
            var result = await _connectorClient.CallAsync<FinanceGetBalanceResponse>(
                line.SiteId,
                operation,
                new FinanceGetBalanceRequest(session.ActiveCustomerCode ?? string.Empty, DateTime.UtcNow),
                TimeSpan.FromSeconds(20),
                ct);

            return await BuildRepliesAsync(msg, $"Balance: {result.Balance:0.00} {result.Currency} (as at {result.AsAtDate:yyyy-MM-dd})", ct);
        }

        if (text == "age")
        {
            var operation = await _lineRepository.GetOperationNameAsync(line.PhoneNumberId, "AGE", ct) ?? "finance.age";
            var result = await _connectorClient.CallAsync<FinanceGetAgeSummaryResponse>(
                line.SiteId,
                operation,
                new FinanceGetAgeSummaryRequest(session.ActiveCustomerCode ?? string.Empty, DateTime.UtcNow),
                TimeSpan.FromSeconds(20),
                ct);

            var lines = result.Buckets.Select(b => $"{b.BucketName}: {b.Amount:0.00}");
            return await BuildRepliesAsync(msg, "Age summary:\n" + string.Join("\n", lines), ct);
        }

        return await BuildRepliesAsync(msg, "Unknown command. Type menu.", ct);
    }

    private async Task<string> BuildMenuTextAsync(string phoneNumberId, CancellationToken ct)
    {
        var features = await _lineRepository.GetMenuAsync(phoneNumberId, ct);
        var commands = features.Select(f => f.FeatureName.ToLowerInvariant()).ToList();
        if (!commands.Contains("menu")) commands.Insert(0, "menu");
        if (!commands.Contains("change customer")) commands.Add("change customer");
        if (!commands.Contains("logout")) commands.Add("logout");
        return "Commands: " + string.Join(", ", commands);
    }

    private async Task<IReadOnlyList<OutboundMessage>> BuildRepliesAsync(InboundMessage msg, string text, CancellationToken ct)
    {
        await _messageLogRepository.InsertAsync(new MessageLog
        {
            PhoneNumberId = msg.To,
            FromNumber = msg.From,
            Direction = Enums.MessageDirection.Out,
            Provider = msg.Provider,
            ProviderMessageId = null,
            MessageType = "TEXT",
            BodyText = text,
            RawJson = null
        }, ct);

        return [new OutboundMessage(Channel.WhatsApp, msg.From, text)];
    }
}
