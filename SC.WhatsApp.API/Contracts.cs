namespace SC.WhatsApp.API
{
    public sealed record ConnectorRequest(
    string RequestId,
    string Operation,          // e.g. "auth.getIdentity", "finance.balance"
    string SiteId,             // where to execute
    object Payload             // operation-specific JSON
);

    public sealed record ConnectorResponse(
        string RequestId,
        bool Ok,
        object? Result = null,
        string? Error = null
    );

    public sealed record ConnectorHello(
        string SiteId,
        string ConnectorInstanceId, // machine/app instance
        string Version,
        string[] Operations          // supported operations
    );

}
