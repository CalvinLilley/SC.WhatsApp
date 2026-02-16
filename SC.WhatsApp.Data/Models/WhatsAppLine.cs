#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class WhatsAppLine
{
    /// <summary>
    /// Meta: value.metadata.phone_number_id
    /// </summary>
    public string PhoneNumberId { get; set; } = default!;

    public string LineName { get; set; } = default!;
    public string SiteId { get; set; } = default!;
    public bool IsActive { get; set; } = true;

    // Auth config per line
    public bool AuthRequired { get; set; } = true;
    public int SessionTtlMinutes { get; set; } = 1440;

    public bool SecurityQuestionEnabled { get; set; } = true;
    public string? SecurityQuestionField { get; set; } // use enum later if you want
    public string? SecurityQuestionPrompt { get; set; }

    public bool OtpEnabled { get; set; } = false;
    public int OtpCodeExpiryMinutes { get; set; } = 10;
    public int OtpTrustDays { get; set; } = 0;

    public DateTime CreatedUtc { get; set; }
}
