namespace AddisEats.Api.Background;

using AddisEats.Api.Services;

/// <summary>
/// Background service that drains queued notification jobs and creates one DI scope per job.
/// </summary>
public sealed class NotificationWorker : BackgroundService
{
    private readonly INotificationJobQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationWorker> _logger;

    public NotificationWorker(
        INotificationJobQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var userStore = scope.ServiceProvider.GetRequiredService<IUserStore>();
                var renderer = scope.ServiceProvider.GetRequiredService<IEmailTemplateRenderer>();
                var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

                var order = job.Order;
                var customer = order.CustomerId > 0 ? userStore.GetById(order.CustomerId) : null;
                var recipientEmail = !string.IsNullOrWhiteSpace(customer?.Email)
                    ? customer.Email
                    : $"customer-{order.CustomerId}@addiseats.et";

                var emailMessage = renderer.RenderOrderConfirmed(
                    order,
                    job.RestaurantName,
                    recipientEmail);

                await emailSender.SendAsync(emailMessage, stoppingToken);

                _logger.LogInformation(
                    "Background NotificationWorker sent confirmation email for order {OrderId} to {RecipientEmail}",
                    order.Id,
                    recipientEmail);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "NotificationWorker failed processing confirmation email for order {OrderId}",
                    job.Order.Id);
            }
        }
    }
}
