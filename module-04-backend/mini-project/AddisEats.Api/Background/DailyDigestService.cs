namespace AddisEats.Api.Background;

using System.Globalization;
using System.Net;
using System.Text;
using AddisEats.Api.Models;
using AddisEats.Api.Services;
using AddisEats.Api.Services.Complaints;
using AddisEats.Api.Services.Notifications;

public sealed class DailyDigestService : BackgroundService
{
    private const int AddisRunHour = 21;
    private const int AddisRunMinute = 0;
    private const string DigestRecipient = "admin@addiseats.et";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DailyDigestService> _logger;

    public DailyDigestService(
        IServiceScopeFactory scopeFactory,
        ILogger<DailyDigestService> logger)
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
                TimeSpan delay;
                using (var scope = _scopeFactory.CreateScope())
                {
                    var clock = scope.ServiceProvider.GetRequiredService<IClock>();
                    delay = GetDelayUntilNextAddisRun(clock.UtcNow);
                }

                await Task.Delay(delay, stoppingToken);
                await SendDigestOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DailyDigestService failed during digest cycle");
            }
        }

        _logger.LogInformation("DailyDigestService stopped cleanly.");
    }

    internal static TimeSpan GetDelayUntilNextAddisRun(DateTime utcNow)
    {
        var utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        var addisTz = AddisTimeZone.Resolve();
        var addisNow = TimeZoneInfo.ConvertTimeFromUtc(utc, addisTz);
        var nextAddisRun = new DateTime(addisNow.Year, addisNow.Month, addisNow.Day, AddisRunHour, AddisRunMinute, 0);

        if (addisNow >= nextAddisRun)
        {
            nextAddisRun = nextAddisRun.AddDays(1);
        }

        var nextUtcRun = TimeZoneInfo.ConvertTimeToUtc(nextAddisRun, addisTz);
        var delay = nextUtcRun - utc;
        return delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
    }

    internal async Task SendDigestOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
        var complaintService = scope.ServiceProvider.GetRequiredService<IComplaintService>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        var addisTz = AddisTimeZone.Resolve();
        var addisNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(clock.UtcNow, DateTimeKind.Utc), addisTz);
        var targetDate = addisNow.Date;

        var todaysOrders = orderService.GetAll()
            .Where(o => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(o.CreatedAt, DateTimeKind.Utc), addisTz).Date == targetDate)
            .ToList();

        var todaysComplaints = complaintService.GetAll()
            .Where(c => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(c.CreatedAt, DateTimeKind.Utc), addisTz).Date == targetDate)
            .ToList();

        var totalRevenueEtb = todaysOrders.Sum(o => o.TotalAmount);
        var dateLabel = addisNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var textBody = new StringBuilder()
            .AppendLine($"Addis Eats Daily Digest - {dateLabel} (21:00 EAT)")
            .AppendLine($"Orders today: {todaysOrders.Count}")
            .AppendLine(string.Create(CultureInfo.InvariantCulture, $"Total order volume: ETB {totalRevenueEtb:N2}"))
            .AppendLine($"Complaints today: {todaysComplaints.Count}")
            .ToString();

        var htmlBody = string.Create(
            CultureInfo.InvariantCulture,
            $"<h2>Addis Eats Daily Digest - {WebUtility.HtmlEncode(dateLabel)} (21:00 EAT)</h2><ul><li>Orders today: {todaysOrders.Count}</li><li>Total order volume: ETB {totalRevenueEtb:N2}</li><li>Complaints today: {todaysComplaints.Count}</li></ul>");

        var message = new EmailMessage(
            DigestRecipient,
            $"Addis Eats Daily Digest - {dateLabel}",
            htmlBody,
            textBody,
            $"daily-digest:{dateLabel}");

        await emailSender.SendAsync(message, cancellationToken);
        _logger.LogInformation("DailyDigestService sent digest for {DigestDate}", dateLabel);
    }
}
