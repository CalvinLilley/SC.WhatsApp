using Microsoft.Extensions.Caching.Memory;

namespace Solutus.WhatsApp.Api.Core.Services;

public interface IMessageDeduplicator
{
    bool TryMarkProcessed(string provider, string providerMessageId, TimeSpan ttl);
}

public sealed class MessageDeduplicator : IMessageDeduplicator
{
    private readonly IMemoryCache _cache;
    public MessageDeduplicator(IMemoryCache cache) => _cache = cache;

    public bool TryMarkProcessed(string provider, string providerMessageId, TimeSpan ttl)
    {
        var key = $"{provider}:{providerMessageId}";
        if (_cache.TryGetValue(key, out _)) return false;

        _cache.Set(key, true, ttl);
        return true;
    }
}
