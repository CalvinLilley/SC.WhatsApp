#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class Feature
{
    /// <summary>
    /// e.g. BALANCE, AGE, STATEMENT, CHANGE_CUSTOMER
    /// </summary>
    public string FeatureCode { get; set; } = default!;
    public string FeatureName { get; set; } = default!;
    public int SortOrder { get; set; } = 100;
    public bool IsActive { get; set; } = true;
}
