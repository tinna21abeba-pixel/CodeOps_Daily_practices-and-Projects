namespace AddisEats.Api.Services.Notifications;

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using AddisEats.Api.Models;
using Microsoft.Extensions.Options;

public interface IEmailIdempotencyStore
{
    bool IsSent(string idempotencyKey);
    bool TryBegin(string idempotencyKey);
    void MarkSent(string idempotencyKey);
    void Release(string idempotencyKey);
}

public sealed class InMemoryEmailIdempotencyStore : IEmailIdempotencyStore
{
    private enum EntryState
    {
        InProgress,
        Sent
    }

    private readonly ConcurrentDictionary<string, EntryState> _entries = new(StringComparer.Ordinal);

    public bool IsSent(string idempotencyKey) =>
        _entries.TryGetValue(idempotencyKey, out var state) && state == EntryState.Sent;

    public bool TryBegin(string idempotencyKey) =>
        _entries.TryAdd(idempotencyKey, EntryState.InProgress);

    public void MarkSent(string idempotencyKey) =>
        _entries[idempotencyKey] = EntryState.Sent;

    public void Release(string idempotencyKey) =>
        _entries.TryRemove(new KeyValuePair<string, EntryState>(idempotencyKey, EntryState.InProgress));
}

public interface IEmailTemplateRenderer
{
    EmailMessage RenderOrderConfirmed(Order order, string restaurantName, string recipientEmail);
}

public sealed class EmailTemplateRenderer : IEmailTemplateRenderer
{
    private readonly string _templatesDirectory;

    public EmailTemplateRenderer(IHostEnvironment environment)
    {
        var contentRootTemplates = Path.Combine(environment.ContentRootPath, "EmailTemplates");
        _templatesDirectory = Directory.Exists(contentRootTemplates)
            ? contentRootTemplates
            : Path.Combine(AppContext.BaseDirectory, "EmailTemplates");
    }

    public EmailMessage RenderOrderConfirmed(Order order, string restaurantName, string recipientEmail)
    {
        var orderIdText = order.Id.ToString(CultureInfo.InvariantCulture);
        var totalEtb = string.Create(CultureInfo.InvariantCulture, $"ETB {order.TotalAmount:N2}");
        var addisTime = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc),
            AddisTimeZone.Resolve()).ToString("yyyy-MM-dd HH:mm 'EAT'", CultureInfo.InvariantCulture);

        var htmlPath = Path.Combine(_templatesDirectory, "order-conformed.en.html");
        var textPath = Path.Combine(_templatesDirectory, "order-confirmed.en.txt");

        string htmlBody;
        if (File.Exists(htmlPath))
        {
            htmlBody = File.ReadAllText(htmlPath, Encoding.UTF8)
                .Replace("{{ customerName}}", WebUtility.HtmlEncode(order.CustomerName), StringComparison.Ordinal)
                .Replace("{{customerName}}", WebUtility.HtmlEncode(order.CustomerName), StringComparison.Ordinal)
                .Replace("{{orderReference}}", WebUtility.HtmlEncode(orderIdText), StringComparison.Ordinal)
                .Replace("string{{totalETB}}", WebUtility.HtmlEncode(totalEtb), StringComparison.Ordinal)
                .Replace("{{totalETB}}", WebUtility.HtmlEncode(totalEtb), StringComparison.Ordinal)
                .Replace("{{orderTime}}", WebUtility.HtmlEncode(addisTime), StringComparison.Ordinal);
        }
        else
        {
            htmlBody = $"<h2>Order Confirmed</h2><p>Order #{WebUtility.HtmlEncode(orderIdText)} at {WebUtility.HtmlEncode(restaurantName)} - {WebUtility.HtmlEncode(totalEtb)}</p>";
        }

        string textBody;
        if (File.Exists(textPath))
        {
            textBody = File.ReadAllText(textPath, Encoding.UTF8)
                .Replace("{{customerName}}", order.CustomerName, StringComparison.Ordinal)
                .Replace("{{orderReference}}", orderIdText, StringComparison.Ordinal)
                .Replace("string{{totalETB}}", totalEtb, StringComparison.Ordinal)
                .Replace("{{totalETB}}", totalEtb, StringComparison.Ordinal)
                .Replace("{{orderTime}}", addisTime, StringComparison.Ordinal);
        }
        else
        {
            textBody = $"Order #{orderIdText} confirmed at {restaurantName}. Total: {totalEtb}. Time: {addisTime}.";
        }

        return new EmailMessage(
            recipientEmail,
            $"Order #{order.Id} Confirmed - Addis Eats",
            htmlBody,
            textBody,
            $"order-confirmed:{order.Id}");
    }
}

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed class FileEmailSender
{
    private readonly string _outboxPath;
    private readonly string _fromHeader;
    private readonly IClock _clock;
    private readonly ILogger<FileEmailSender> _logger;

    public FileEmailSender(
        IHostEnvironment environment,
        IOptions<EmailOptions> options,
        IClock clock,
        ILogger<FileEmailSender> logger)
    {
        var emailOptions = options.Value;
        var configuredOutbox = emailOptions.OutboxPath;
        var rawOutbox = string.IsNullOrWhiteSpace(configuredOutbox)
            ? Path.Combine(environment.ContentRootPath, "outbox")
            : Path.IsPathRooted(configuredOutbox)
                ? configuredOutbox
                : Path.Combine(environment.ContentRootPath, configuredOutbox);

        _outboxPath = Path.GetFullPath(rawOutbox);
        _fromHeader = $"{SanitizeHeaderValue(emailOptions.FromName)} <{SanitizeHeaderValue(emailOptions.FromAddress)}>";
        _clock = clock;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        Directory.CreateDirectory(_outboxPath);

        var nowUtc = _clock.UtcNow;
        var fileName = ResolveFileName(message.IdempotencyKey, nowUtc);
        var fullPath = Path.Combine(_outboxPath, fileName);

        if (message.IdempotencyKey is not null && File.Exists(fullPath))
        {
            return;
        }

        var messageId = $"<{Guid.NewGuid():N}@addiseats.et>";
        var boundary = $"addiseats-alt-{Guid.NewGuid():N}";
        var emlContent = BuildEmlContent(message, nowUtc, messageId, boundary);
        await File.WriteAllTextAsync(fullPath, emlContent, new UTF8Encoding(false), cancellationToken);

        _logger.LogInformation("Email written to outbox file {FileName}", fileName);
    }

    private static string ResolveFileName(string? idempotencyKey, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return $"{nowUtc:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}.eml";
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey))).ToLowerInvariant()[..16];
        var safePrefix = new string(idempotencyKey.Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray());
        return $"{safePrefix}_{hash}.eml";
    }

    private string BuildEmlContent(EmailMessage message, DateTime nowUtc, string messageId, string boundary)
    {
        var sb = new StringBuilder();
        sb.Append("From: ").Append(_fromHeader).Append("\r\n");
        sb.Append("To: ").Append(SanitizeHeaderValue(message.To)).Append("\r\n");
        sb.Append("Subject: ").Append(SanitizeHeaderValue(message.Subject)).Append("\r\n");
        sb.Append("Date: ").Append(new DateTimeOffset(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc)).ToString("r", CultureInfo.InvariantCulture)).Append("\r\n");
        sb.Append("Message-ID: ").Append(messageId).Append("\r\n");
        if (message.IdempotencyKey is not null)
        {
            sb.Append("X-Idempotency-Key: ").Append(SanitizeHeaderValue(message.IdempotencyKey)).Append("\r\n");
        }
        sb.Append("MIME-Version: 1.0\r\n");
        sb.Append("Content-Type: multipart/alternative; boundary=\"").Append(boundary).Append("\"\r\n");
        sb.Append("\r\n");
        sb.Append("--").Append(boundary).Append("\r\n");
        sb.Append("Content-Type: text/plain; charset=utf-8\r\n");
        sb.Append("Content-Transfer-Encoding: 8bit\r\n");
        sb.Append("\r\n");
        sb.Append(NormalizeLineEndings(message.TextBody)).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("--").Append(boundary).Append("\r\n");
        sb.Append("Content-Type: text/html; charset=utf-8\r\n");
        sb.Append("Content-Transfer-Encoding: 8bit\r\n");
        sb.Append("\r\n");
        sb.Append(NormalizeLineEndings(message.HtmlBody)).Append("\r\n");
        sb.Append("\r\n");
        sb.Append("--").Append(boundary).Append("--\r\n");
        return sb.ToString();
    }

    private static string SanitizeHeaderValue(string value) =>
        value.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();

    private static string NormalizeLineEndings(string value) =>
        value.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
}

public sealed class ResilientEmailSender : IEmailSender
{
    private readonly FileEmailSender _innerSender;
    private readonly IEmailIdempotencyStore _idempotencyStore;
    private readonly EmailOptions _options;
    private readonly ILogger<ResilientEmailSender> _logger;

    public ResilientEmailSender(
        FileEmailSender innerSender,
        IEmailIdempotencyStore idempotencyStore,
        IOptions<EmailOptions> options,
        ILogger<ResilientEmailSender> logger)
    {
        _innerSender = innerSender;
        _idempotencyStore = idempotencyStore;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        var key = message.IdempotencyKey;
        if (key is not null)
        {
            if (_idempotencyStore.IsSent(key) || !_idempotencyStore.TryBegin(key))
            {
                return;
            }
        }

        var maxAttempts = Math.Max(1, _options.MaxRetryAttempts);
        var initialBackoffMs = Math.Max(1, _options.InitialBackoffMs);
        var simulatedTimeouts = Math.Max(0, _options.SimulateTimeoutsBeforeSuccess);
        var succeeded = false;

        try
        {
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    if (attempt <= simulatedTimeouts)
                    {
                        throw new TimeoutException($"Simulated email transport timeout on attempt {attempt}.");
                    }

                    await _innerSender.SendAsync(message, cancellationToken);
                    if (key is not null)
                    {
                        _idempotencyStore.MarkSent(key);
                    }

                    succeeded = true;
                    return;
                }
                catch (TimeoutException ex) when (attempt < maxAttempts)
                {
                    var delayMs = initialBackoffMs * (1 << (attempt - 1));
                    _logger.LogWarning(
                        ex,
                        "Email attempt {Attempt}/{MaxAttempts} timed out; retrying in {DelayMs} ms",
                        attempt,
                        maxAttempts,
                        delayMs);

                    await Task.Delay(TimeSpan.FromMilliseconds(delayMs), cancellationToken);
                }
            }
        }
        finally
        {
            if (!succeeded && key is not null)
            {
                _idempotencyStore.Release(key);
            }
        }
    }
}
