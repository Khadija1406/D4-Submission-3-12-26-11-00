using Microsoft.Extensions.Caching.Memory;

namespace PulseMvc.Services;

public interface IPulseCacheService
{
    Task<T> GetOrCreateUserCacheAsync<T>(string userId, string keySuffix, Func<Task<T>> factory, TimeSpan? sliding = null);
    void InvalidateUserCache(string userId);
}

public class PulseCacheService : IPulseCacheService
{
    private readonly IMemoryCache _cache;

    public PulseCacheService(IMemoryCache cache)
    {
        _cache = cache;
    }

    private static string BuildKey(string userId, string suffix) => $"pulse:{userId}:{suffix}";

    public async Task<T> GetOrCreateUserCacheAsync<T>(string userId, string keySuffix, Func<Task<T>> factory, TimeSpan? sliding = null)
    {
        var key = BuildKey(userId, keySuffix);
        if (_cache.TryGetValue(key, out T? existing) && existing is not null)
        {
            return existing;
        }

        var value = await factory();
        var options = new MemoryCacheEntryOptions()
            .SetSlidingExpiration(sliding ?? TimeSpan.FromMinutes(10))
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));

        _cache.Set(key, value, options);
        return value;
    }

    public void InvalidateUserCache(string userId)
    {
        _cache.Remove(BuildKey(userId, "reports"));
        _cache.Remove(BuildKey(userId, "metrics"));
        _cache.Remove(BuildKey(userId, "workspace"));
    }
}
