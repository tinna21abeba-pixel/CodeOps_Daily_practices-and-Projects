namespace AddisEats.Api.Background;

using AddisEats.Api.Services;

/// <summary>
/// Hourly background service that deletes orphaned uploaded files not referenced by any menu item or order.
/// </summary>
public sealed class OrphanedFileSweeperService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan OrphanGracePeriod = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrphanedFileSweeperService> _logger;

    public OrphanedFileSweeperService(
        IServiceScopeFactory scopeFactory,
        ILogger<OrphanedFileSweeperService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(SweepInterval, stoppingToken);
                await SweepOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OrphanedFileSweeperService failed during sweep cycle");
            }
        }

        _logger.LogInformation("OrphanedFileSweeperService stopped cleanly.");
    }

    internal async Task<int> SweepOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var fileStorage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var restaurantService = scope.ServiceProvider.GetRequiredService<IRestaurantService>();
        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        if (!Directory.Exists(fileStorage.RootPath))
        {
            return 0;
        }

        var referencedKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var restaurant in restaurantService.Search(limit: int.MaxValue))
        {
            foreach (var item in restaurant.Menu)
            {
                if (!string.IsNullOrWhiteSpace(item.Photo?.StorageKey))
                {
                    referencedKeys.Add(NormalizeKey(item.Photo.StorageKey));
                }
            }
        }

        foreach (var order in orderService.GetAll())
        {
            if (!string.IsNullOrWhiteSpace(order.DeliveryConfirmation?.StorageKey))
            {
                referencedKeys.Add(NormalizeKey(order.DeliveryConfirmation.StorageKey));
            }
        }

        var cutoffUtc = clock.UtcNow - OrphanGracePeriod;
        var deletedCount = 0;

        foreach (var filePath in Directory.EnumerateFiles(fileStorage.RootPath, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var relativeKey = NormalizeKey(Path.GetRelativePath(fileStorage.RootPath, filePath));
            if (referencedKeys.Contains(relativeKey))
            {
                continue;
            }

            if (File.GetLastWriteTimeUtc(filePath) > cutoffUtc)
            {
                continue;
            }

            await fileStorage.DeleteAsync(relativeKey, cancellationToken);
            deletedCount++;
        }

        _logger.LogInformation("OrphanedFileSweeperService completed sweep; deleted {DeletedCount} orphaned files", deletedCount);
        return deletedCount;
    }

    private static string NormalizeKey(string storageKey) =>
        storageKey.Replace('\\', '/').TrimStart('/');
}
