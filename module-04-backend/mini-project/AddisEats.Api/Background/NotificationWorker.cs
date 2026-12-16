namespace AddisEats.Api.Background;

using AddisEats.Api.Services.Auth;
using AddisEats.Api.Services.Notifications;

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
        try
        {
            await foreach (var job in _queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
                    var emailRenderer = scope.ServiceProvider.GetRequiredService<IEmailTemplateRenderer>();
                    var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
                    var smsRenderer = scope.ServiceProvider.GetRequiredService<ISmsTemplateRenderer>();
                    var smsSender = scope.ServiceProvider.GetRequiredService<ISmsSender>();

                    var order = job.Order;
                    var customer = order.CustomerId != Guid.Empty ? userRepository.GetById(order.CustomerId) : null;
                    var recipientEmail = !string.IsNullOrWhiteSpace(customer?.Email)
                        ? customer.Email
                        : $"customer-{order.CustomerId:N}@addiseats.et";

                    var emailMessage = emailRenderer.RenderOrderConfirmed(order, job.RestaurantName, recipientEmail);
                    await emailSender.SendAsync(emailMessage, stoppingToken);

                    var smsMessage = smsRenderer.RenderOrderConfirmed(order, job.RestaurantName);
                    await smsSender.SendAsync(smsMessage, stoppingToken);

                    _logger.LogInformation(
                        "NotificationWorker delivered email and SMS for order {OrderId}",
                        order.Id);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "NotificationWorker failed processing notifications for order {OrderId}",
                        job.Order.Id);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }

        _logger.LogInformation("NotificationWorker stopped cleanly.");
    }
}
