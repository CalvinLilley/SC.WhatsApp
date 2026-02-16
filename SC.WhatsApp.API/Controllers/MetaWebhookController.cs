using Microsoft.AspNetCore.Mvc;
using Solutus.WhatsApp.Api.Core.Services;
using Solutus.WhatsApp.Api.Providers.Meta.Services;

namespace SC.WhatsApp.API.Controllers;

[ApiController]
[Route("webhooks/meta/whatsapp")]
public class MetaWebhookController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly ILogger<MetaWebhookController> _logger;

    public MetaWebhookController(IConfiguration config, ILogger<MetaWebhookController> logger)
    {
        _config = config;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Verify(
        [FromQuery(Name = "hub.mode")] string mode,
        [FromQuery(Name = "hub.challenge")] string challenge,
        [FromQuery(Name = "hub.verify_token")] string verifyToken)
    {
        var expectedToken = _config["WhatsApp:Meta:VerifyToken"];

        if (mode == "subscribe" && verifyToken == expectedToken)
            return Ok(challenge);

        return Unauthorized();
    }

    [HttpPost]
    public async Task<IActionResult> Receive(
        [FromServices] IEnumerable<IInboundMapper> mappers,
        [FromServices] IBotOrchestrator orchestrator,
        [FromServices] IWhatsAppSender sender,
        [FromServices] IMessageDeduplicator dedupe)
    {
        string rawBody;
        using (var reader = new StreamReader(Request.Body))
            rawBody = await reader.ReadToEndAsync();

        try
        {
            var mapper = mappers.FirstOrDefault(m => m.ProviderName == "Meta");
            if (mapper is null)
            {
                _logger.LogError("No inbound mapper registered for provider Meta.");
                return Ok(); // don't trigger retries
            }

            foreach (var inbound in mapper.Map(rawBody))
            {
                // Deduplicate by provider message id
                if (!dedupe.TryMarkProcessed(inbound.Provider, inbound.ProviderMessageId, TimeSpan.FromHours(6)))
                    continue;

                var outs = await orchestrator.HandleAsync(inbound);

                foreach (var o in outs)
                    await sender.SendTextAsync(o.To, o.Text);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing Meta webhook. Raw: {Raw}", rawBody);
            // Return OK to prevent endless retries while you debug
        }

        return Ok();
    }
}
