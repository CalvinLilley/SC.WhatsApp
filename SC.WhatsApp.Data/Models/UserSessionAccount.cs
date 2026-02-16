#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class UserSessionAccount
{
    public long SessionId { get; set; }
    public string CustomerCode { get; set; } = default!;
    public string? CustomerName { get; set; }
    public string? SiteKey { get; set; }
    public int SortOrder { get; set; } = 100;
}
