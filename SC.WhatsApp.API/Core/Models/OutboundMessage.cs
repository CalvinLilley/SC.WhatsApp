namespace Solutus.WhatsApp.Api.Core.Models;

public sealed record OutboundMessage(
    Channel Channel,
    string To,
    string Text
);
