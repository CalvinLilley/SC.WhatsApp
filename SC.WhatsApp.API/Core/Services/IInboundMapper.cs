using Solutus.WhatsApp.Api.Core.Models;

namespace Solutus.WhatsApp.Api.Core.Services;

public interface IInboundMapper
{
    string ProviderName { get; }
    IEnumerable<InboundMessage> Map(string rawJson);
}
