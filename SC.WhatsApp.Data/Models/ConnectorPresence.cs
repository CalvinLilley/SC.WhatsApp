#nullable enable
namespace SC.WhatsApp.Data.Models;

public sealed class ConnectorPresence
{
    public string SiteId { get; set; } = default!;
    public string ConnectionId { get; set; } = default!;
    public string ConnectorInstanceId { get; set; } = default!;
    public string? Version { get; set; }
    public DateTime LastSeenUtc { get; set; }
    public bool Online { get; set; }
}
