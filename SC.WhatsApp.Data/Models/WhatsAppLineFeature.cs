#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class WhatsAppLineFeature
{
    public string PhoneNumberId { get; set; } = default!;
    public string FeatureCode { get; set; } = default!;
    public bool IsEnabled { get; set; } = true;
    public int? SortOrder { get; set; }
}
