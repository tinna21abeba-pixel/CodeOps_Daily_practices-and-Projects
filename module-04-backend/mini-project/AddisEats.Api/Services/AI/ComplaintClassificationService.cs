namespace AddisEats.Api.Services.AI;

using AddisEats.Api.Common;
using AddisEats.Api.Models;
using Microsoft.Extensions.Options;

public interface IComplaintClassificationService
{
    Task<Result<Classification>> ClassifyAsync(string rawDescription, CancellationToken cancellationToken = default);
}

public sealed class ComplaintClassificationService : IComplaintClassificationService
{
    private readonly IAiClient _aiClient;
    private readonly IPiiRedactor _piiRedactor;
    private readonly IComplaintClassificationCache _cache;
    private readonly AiOptions _options;
    private readonly ILogger<ComplaintClassificationService> _logger;

    public ComplaintClassificationService(
        IAiClient aiClient,
        IPiiRedactor piiRedactor,
        IComplaintClassificationCache cache,
        IOptions<AiOptions> options,
        ILogger<ComplaintClassificationService> logger)
    {
        _aiClient = aiClient;
        _piiRedactor = piiRedactor;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Result<Classification>> ClassifyAsync(
        string rawDescription,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
        {
            return Result<Classification>.Failure(Error.AiFeatureDisabled());
        }

        var sanitized = _piiRedactor.Redact(rawDescription);
        if (_piiRedactor.ContainsPersonalData(sanitized))
        {
            sanitized = _piiRedactor.Redact(sanitized);
        }

        var contentHash = _cache.ComputeHash(sanitized);
        if (_cache.TryGet(contentHash, out var cached) && cached is not null)
        {
            _logger.LogInformation(
                "Complaint classification cache hit. ContentHash: {ContentHash}, Category: {Category}",
                contentHash,
                cached.Category);
            return Result<Classification>.Success(cached);
        }

        var result = await _aiClient.ClassifyComplaintAsync(sanitized, cancellationToken);
        if (result.IsSuccess && result.Value is not null)
        {
            var ttl = TimeSpan.FromMinutes(Math.Max(1, _options.CacheMinutes));
            _cache.Set(contentHash, result.Value, ttl);
            return result;
        }

        _logger.LogWarning(
            "Complaint classification did not succeed and was not cached. ContentHash: {ContentHash}, ErrorCode: {ErrorCode}",
            contentHash,
            result.Error.Code);
        return result;
    }
}
