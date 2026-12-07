namespace AddisEats.Api.Services;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AddisEats.Api.Models;
using Microsoft.Extensions.Options;

public class FileEmailSender : IEmailSender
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
        var fromName = SanitizeHeaderValue(emailOptions.FromName);
        var fromAddress = SanitizeHeaderValue(emailOptions.FromAddress);
        _fromHeader = $"{fromName} <{fromAddress}>";
        _clock = clock;
        _logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        Directory.CreateDirectory(_outboxPath);

        var nowUtc = _clock.UtcNow;
        var messageId = $"<{Guid.NewGuid():N}@addiseats.et>";
        var boundary = $"addiseats-alt-{Guid.NewGuid():N}";
        var fileName = ResolveFileName(message.IdempotencyKey, nowUtc);
        var fullPath = Path.Combine(_outboxPath, fileName);

        if (message.IdempotencyKey is not null && File.Exists(fullPath))
        {
            _logger.LogInformation(
                "Skipped writing duplicate outbox file {FileName} for idempotency key {IdempotencyKey}",
                fileName,
                message.IdempotencyKey);
            return;
        }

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

    private static string SanitizeHeaderValue(string value)
    {
        return value.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
    }

    private static string NormalizeLineEndings(string value)
    {
        return value.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n");
    }
}
