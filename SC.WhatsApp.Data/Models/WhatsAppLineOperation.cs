#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class WhatsAppLineOperation
{
    public string PhoneNumberId { get; set; } = default!;
    public string FeatureCode { get; set; } = default!;

    /// <summary>
    /// Logical operation name executed on the on-site connector (SignalR).
    /// Example: finance.balance, auth.getIdentity
    /// </summary>
    public string OperationName { get; set; } = default!;

    public string? ConfigJson { get; set; }
    public bool IsActive { get; set; } = true;
}
