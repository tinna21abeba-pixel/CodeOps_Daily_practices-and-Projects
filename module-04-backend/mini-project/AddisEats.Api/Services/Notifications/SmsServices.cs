namespace AddisEats.Api.Services.Notifications;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AddisEats.Api.Models;
using Microsoft.Extensions.Options;

public static class AddisTimeZone
{
    public static TimeZoneInfo Resolve()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Addis_Ababa");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("E. Africa Standard Time");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone("EAT", TimeSpan.FromHours(3), "East Africa Time", "East Africa Time");
            }
        }
    }
}

public interface ISmsTemplateRenderer
{
    SmsMessage RenderOrderConfirmed(Order order, string restaurantName);
}

public sealed class SmsTemplateRenderer : ISmsTemplateRenderer
{
    public SmsMessage RenderOrderConfirmed(Order order, string restaurantName)
    {
        var addisTime = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc),
            AddisTimeZone.Resolve()).ToString("HH:mm", CultureInfo.InvariantCulture);

        var body = string.Create(
            CultureInfo.InvariantCulture,
            $"AddisEats: Order #{order.Id} at {restaurantName} confirmed. Total ETB {order.TotalAmount:N2} ({addisTime} EAT).");

        return new SmsMessage(order.CustomerPhone, body, $"order-confirmed-sms:{order.Id}");
    }
}

public interface ISmsSender
{
    Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}

public sealed class FileSmsSender : ISmsSender
{
    private readonly string _outboxPath;
    private readonly IClock _clock;
    private readonly ILogger<FileSmsSender> _logger;

    public FileSmsSender(
        IHostEnvironment environment,
        IOptions<EmailOptions> options,
        IClock clock,
        ILogger<FileSmsSender> logger)
    {
        var configuredOutbox = options.Value.OutboxPath;
        var rawOutbox = string.IsNullOrWhiteSpace(configuredOutbox)
            ? Path.Combine(environment.ContentRootPath, "outbox")
            : Path.IsPathRooted(configuredOutbox)
                ? configuredOutbox
                : Path.Combine(environment.ContentRootPath, configuredOutbox);

        _outboxPath = Path.GetFullPath(rawOutbox);
        _clock = clock;
        _logger = logger;
    }

    public async Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        Directory.CreateDirectory(_outboxPath);

        var fileName = ResolveFileName(message.IdempotencyKey, _clock.UtcNow);
        var fullPath = Path.Combine(_outboxPath, fileName);

        if (message.IdempotencyKey is not null && File.Exists(fullPath))
        {
            return;
        }

        var content = new StringBuilder()
            .AppendLine($"To: {message.To}")
            .AppendLine($"Characters: {message.Body.Length}")
            .AppendLine($"Idempotency-Key: {message.IdempotencyKey ?? "(none)"}")
            .AppendLine()
            .AppendLine(message.Body)
            .ToString();

        await File.WriteAllTextAsync(fullPath, content, new UTF8Encoding(false), cancellationToken);
        _logger.LogInformation("SMS written to outbox file {FileName} ({CharCount} chars)", fileName, message.Body.Length);
    }

    private static string ResolveFileName(string? idempotencyKey, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return $"{nowUtc:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}.sms.txt";
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey))).ToLowerInvariant()[..16];
        var safePrefix = new string(idempotencyKey.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray());
        return $"{safePrefix}_{hash}.sms.txt";
    }
}
