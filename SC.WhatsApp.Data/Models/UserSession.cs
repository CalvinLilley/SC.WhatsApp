#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class UserSession
{
    public long SessionId { get; set; }
    public string PhoneNumberId { get; set; } = default!;
    public string FromNumber { get; set; } = default!;

    public DateTime AuthenticatedUntilUtc { get; set; }
    public DateTime? OtpTrustedUntilUtc { get; set; }

    public string? ActiveCustomerCode { get; set; }
    public string? ActiveSiteKey { get; set; }

    public string? AuthState { get; set; }
    public int FailedAuthAttempts { get; set; }
    public DateTime? LockUntilUtc { get; set; }

    public DateTime LastSeenUtc { get; set; }
    public DateTime CreatedUtc { get; set; }
}
