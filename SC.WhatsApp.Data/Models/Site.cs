#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class Site
{
    public string SiteId { get; set; } = default!;
    public string SiteName { get; set; } = default!;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; }
}
