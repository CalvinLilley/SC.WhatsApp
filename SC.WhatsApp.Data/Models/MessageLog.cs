#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class MessageLog
{
    public long MessageLogId { get; set; }
    public string PhoneNumberId { get; set; } = default!;

    public string? FromNumber { get; set; }
    public string Direction { get; set; } = default!; // IN / OUT
    public string Provider { get; set; } = default!;  // Meta / Twilio etc.

    public string? ProviderMessageId { get; set; }
    public string? MessageType { get; set; }
    public string? BodyText { get; set; }
    public string? RawJson { get; set; }

    public DateTime CreatedUtc { get; set; }
}
