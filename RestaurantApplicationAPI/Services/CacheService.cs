using Microsoft.Extensions.Caching.Distributed;
using RestaurantApplicationAPI.ServiceContracts;
using StackExchange.Redis;
using System.Net.Sockets;
using System.Text.Json;

namespace RestaurantApplicationAPI.Services
{
    public class CacheService : ICacheService
    {
        private readonly IDistributedCache _cache;

        public CacheService(IDistributedCache cache)
        {
            _cache = cache;
        }

        public async Task<T?> GetAsync<T>(string key)
        {
            try
            {
                var cachedData = await _cache.GetStringAsync(key);

                if (string.IsNullOrEmpty(cachedData))
                    return default;

                try
                {
                    return JsonSerializer.Deserialize<T>(cachedData);
                }
                catch (JsonException)
                {
                    await RemoveAsync(key);
                    return default;
                }
            }
            catch (Exception ex) when (IsRedisUnavailable(ex))
            {
                return default;
            }
        }

        public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null)
        {
            try
            {
                var dataTobeCached = JsonSerializer.Serialize(value);

                var options = new DistributedCacheEntryOptions().SetAbsoluteExpiration(expiration ?? TimeSpan.FromMinutes(10));

                await _cache.SetStringAsync(key, dataTobeCached, options);
            }
            catch (Exception ex) when (IsRedisUnavailable(ex))
            {
                // TODO: Need to Log Info...
            }
        }

        public async Task RemoveAsync(string key)
        {
            try
            {
                await _cache.RemoveAsync(key);
            }
            catch (Exception ex) when (IsRedisUnavailable(ex))
            {
                // TODO: Need to Log Info...
            }
        }

        private static bool IsRedisUnavailable(Exception exception)
        {
            return exception is RedisException || exception is TimeoutException || exception is SocketException;
        }
    }
}