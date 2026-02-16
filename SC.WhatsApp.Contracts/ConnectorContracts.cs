namespace SC.WhatsApp.Contracts;

public sealed record ConnectorHello(
    string SiteId,
    string ConnectorInstanceId,
    string Version,
    string[] Operations
);

public sealed record ConnectorRequest(
    string RequestId,
    string Operation,
    string SiteId,
    object Payload
);

public sealed record ConnectorResponse(
    string RequestId,
    bool Ok,
    object? Result = null,
    string? Error = null
);

public sealed record AccountDto(string CustomerCode, string? CustomerName, string? SiteKey, string? Email);
public sealed record OtpTargetDto(string TargetId, string EmailTo, string EmailMasked, DateTime ExpiresUtc);
public sealed record AgeBucketDto(string BucketName, decimal Amount);

public sealed record AuthGetIdentityRequest(string FromNumber);
public sealed record AuthGetIdentityResponse(bool IsLinked, IReadOnlyList<AccountDto> Accounts);

public sealed record AuthVerifySecurityRequest(string FromNumber, string QuestionField, string Answer);
public sealed record AuthVerifySecurityResponse(bool Ok);

public sealed record OtpCreateRequest(string FromNumber, int CodeLength, int ExpiresMinutes);
public sealed record OtpCreateResponse(bool Ok, string OtpCode, DateTime ExpiresUtc, string EmailTo, string EmailMasked, string TargetId);

public sealed record OtpVerifyRequest(string FromNumber, string OtpCode);
public sealed record OtpVerifyResponse(bool Ok);

public sealed record FinanceGetBalanceRequest(string CustomerCode, DateTime AsAtDate);
public sealed record FinanceGetBalanceResponse(bool Ok, decimal Balance, string Currency, DateTime AsAtDate);

public sealed record FinanceGetAgeSummaryRequest(string CustomerCode, DateTime AsAtDate);
public sealed record FinanceGetAgeSummaryResponse(bool Ok, DateTime AsAtDate, IReadOnlyList<AgeBucketDto> Buckets);
