using System.Text.Json;
using Solutus.WhatsApp.Api.Core.Models;
using Solutus.WhatsApp.Api.Core.Services;

namespace Solutus.WhatsApp.Api.Providers.Meta.Services;

public sealed class MetaInboundMapper : IInboundMapper
{
    public string ProviderName => "Meta";

    public IEnumerable<InboundMessage> Map(string rawJson)
    {
        using var doc = JsonDocument.Parse(rawJson);
        var root = doc.RootElement;

        if (!root.TryGetProperty("entry", out var entry) || entry.GetArrayLength() == 0)
            yield break;

        foreach (var e in entry.EnumerateArray())
        {
            if (!e.TryGetProperty("changes", out var changes)) continue;

            foreach (var c in changes.EnumerateArray())
            {
                if (!c.TryGetProperty("value", out var value)) continue;

                // "metadata.phone_number_id" is your number id, and messages[0].from is the user
                var to = value.TryGetProperty("metadata", out var metadata) && metadata.TryGetProperty("phone_number_id", out var pni)
                    ? pni.GetString() ?? ""
                    : "";

                if (!value.TryGetProperty("messages", out var messages)) continue;

                foreach (var m in messages.EnumerateArray())
                {
                    var from = m.TryGetProperty("from", out var fromEl) ? fromEl.GetString() ?? "" : "";
                    var id = m.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? Guid.NewGuid().ToString() : "";
                    var typeStr = m.TryGetProperty("type", out var tEl) ? tEl.GetString() ?? "unknown" : "unknown";

                    string? text = null;
                    var msgType = MessageType.Unknown;

                    if (typeStr == "text" && m.TryGetProperty("text", out var textObj))
                    {
                        msgType = MessageType.Text;
                        text = textObj.TryGetProperty("body", out var bodyEl) ? bodyEl.GetString() : null;
                    }

                    yield return new InboundMessage(
                        Provider: ProviderName,
                        Channel: Channel.WhatsApp,
                        ProviderMessageId: id,
                        From: from,
                        To: to,
                        TimestampUtc: DateTimeOffset.UtcNow,
                        Type: msgType,
                        Text: text,
                        RawJson: rawJson
                    );
                }
            }
        }
    }
}
