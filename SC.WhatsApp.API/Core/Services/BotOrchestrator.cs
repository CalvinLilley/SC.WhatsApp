using Solutus.WhatsApp.Api.Core.Models;

namespace Solutus.WhatsApp.Api.Core.Services;

public interface IBotOrchestrator
{
    Task<IReadOnlyList<OutboundMessage>> HandleAsync(InboundMessage msg, CancellationToken ct = default);
}

public sealed class BotOrchestrator : IBotOrchestrator
{
    public Task<IReadOnlyList<OutboundMessage>> HandleAsync(InboundMessage msg, CancellationToken ct = default)
    {
        // Simple router for now
        var text = (msg.Text ?? "").Trim();

        var reply = text.Equals("help", StringComparison.OrdinalIgnoreCase)
            ? "Commands: help, ping, balance, age"
            : text.Equals("ping", StringComparison.OrdinalIgnoreCase)
                ? "pong"
                : $"OK got it: {text}";

        return Task.FromResult<IReadOnlyList<OutboundMessage>>(
            new[] { new OutboundMessage(Channel.WhatsApp, msg.From, reply) }
        );
    }
}
