namespace AddisEats.Api.Services.AI;

using System.Security.Cryptography;
using System.Text;
using AddisEats.Api.Models;
using Microsoft.Extensions.Caching.Memory;

public interface IComplaintClassificationCache
{
    string ComputeHash(string sanitizedText);
    bool TryGet(string contentHash, out Classification? classification);
    void Set(string contentHash, Classification classification, TimeSpan ttl);
}

public sealed class MemoryComplaintClassificationCache : IComplaintClassificationCache
{
    private readonly IMemoryCache _cache;

    public MemoryComplaintClassificationCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public string ComputeHash(string sanitizedText)
    {
        var normalized = sanitizedText.Trim();
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hashBytes);
    }

    public bool TryGet(string contentHash, out Classification? classification) =>
        _cache.TryGetValue(CacheKey(contentHash), out classification);

    public void Set(string contentHash, Classification classification, TimeSpan ttl)
    {
        _cache.Set(CacheKey(contentHash), classification, ttl);
    }

    private static string CacheKey(string contentHash) => $"complaint-classification:{contentHash}";
}
