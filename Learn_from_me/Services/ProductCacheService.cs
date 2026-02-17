using Microsoft.Extensions.Caching.Memory;
using System.Collections.Concurrent;

namespace OvensHug.Services
{
    public interface IProductCacheService
    {
        bool TryGet<T>(string key, out T? value);
        void Set<T>(string key, T value, TimeSpan expiration);
        void InvalidateAll();
    }

    public class ProductCacheService : IProductCacheService
    {
        private readonly IMemoryCache _cache;
        private readonly ConcurrentDictionary<string, byte> _keys = new();

        public ProductCacheService(IMemoryCache cache)
        {
            _cache = cache;
        }

        public bool TryGet<T>(string key, out T? value)
        {
            return _cache.TryGetValue(key, out value);
        }

        public void Set<T>(string key, T value, TimeSpan expiration)
        {
            _keys.TryAdd(key, 0);
            _cache.Set(key, value, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = expiration,
                PostEvictionCallbacks =
                {
                    new PostEvictionCallbackRegistration
                    {
                        EvictionCallback = (evictedKey, _, _, _) =>
                        {
                            _keys.TryRemove(evictedKey.ToString()!, out _);
                        }
                    }
                }
            });
        }

        public void InvalidateAll()
        {
            foreach (var key in _keys.Keys)
            {
                _cache.Remove(key);
            }
            _keys.Clear();
        }
    }
}
