namespace AddisEats.Api.Services.Complaints;

using AddisEats.Api.Models;
using AddisEats.Api.Services.AI;
using Microsoft.Extensions.Options;

public sealed class ComplaintClassificationBackgroundService : BackgroundService
{
    private readonly IComplaintClassificationQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<AiOptions> _options;
    private readonly ILogger<ComplaintClassificationBackgroundService> _logger;

    public ComplaintClassificationBackgroundService(
        IComplaintClassificationQueue queue,
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<AiOptions> options,
        ILogger<ComplaintClassificationBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var complaintId in _queue.DequeueAllAsync(stoppingToken))
            {
                if (!_options.CurrentValue.Enabled)
                {
                    continue;
                }

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var complaintService = scope.ServiceProvider.GetRequiredService<IComplaintService>();
                    var classificationService = scope.ServiceProvider.GetRequiredService<IComplaintClassificationService>();

                    var complaintResult = complaintService.GetById(complaintId);
                    if (complaintResult.IsFailure || complaintResult.Value is null)
                    {
                        continue;
                    }

                    var result = await classificationService.ClassifyAsync(
                        complaintResult.Value.Description,
                        stoppingToken);

                    if (result.IsSuccess && result.Value is not null)
                    {
                        complaintService.TryAttachClassification(complaintId, result.Value);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(
                        "Background classification failed for ComplaintId {ComplaintId}: {ExceptionType}",
                        complaintId,
                        ex.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
