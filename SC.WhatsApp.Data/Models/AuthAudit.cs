#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class AuthAudit
{
    public long AuthAuditId { get; set; }
    public string PhoneNumberId { get; set; } = default!;
    public string FromNumber { get; set; } = default!;
    public string EventType { get; set; } = default!; // e.g. AUTH_STARTED, OTP_SENT, AUTH_OK
    public string? Detail { get; set; }
    public DateTime CreatedUtc { get; set; }
}
