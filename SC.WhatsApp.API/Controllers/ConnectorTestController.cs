using Microsoft.AspNetCore.Mvc;
using Solutus.WhatsApp.Api.Core.Services; // adjust if your IConnectorClient is elsewhere

namespace SC.WhatsApp.API.Controllers;

[ApiController]
[Route("test/connector")]
public class ConnectorTestController : ControllerBase
{
    private readonly IConnectorClient _connector;

    public ConnectorTestController(IConnectorClient connector)
    {
        _connector = connector;
    }

    [HttpGet("ping")]
    public async Task<IActionResult> Ping()
    {
        var result = await _connector.CallAsync<object>(
            siteId: "SITE-DEV",
            operation: "ping",
            payload: new { },
            timeout: TimeSpan.FromSeconds(10));

        return Ok(result);
    }
}
