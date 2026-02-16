namespace Solutus.WhatsApp.Api.Core.Models;

public enum Channel { WhatsApp }
public enum MessageType { Text, ButtonReply, ListReply, Media, Unknown }

public sealed record InboundMessage(
    string Provider,
    Channel Channel,
    string ProviderMessageId,
    string From,
    string To,
    DateTimeOffset TimestampUtc,
    MessageType Type,
    string? Text,
    string RawJson
);
