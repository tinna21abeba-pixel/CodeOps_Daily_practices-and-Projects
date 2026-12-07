namespace AddisEats.Api.Services;

using AddisEats.Api.Models;
using Microsoft.Extensions.Options;

public class ResilientEmailSender : IEmailSender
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
            if (_idempotencyStore.IsSent(key))
            {
                _logger.LogInformation("Duplicate email suppressed for idempotency key {IdempotencyKey}", key);
                return;
            }

            if (!_idempotencyStore.TryBegin(key))
            {
                _logger.LogInformation("Email already in progress or sent for idempotency key {IdempotencyKey}", key);
                return;
            }
        }

        var maxAttempts = Math.Max(1, _options.MaxRetryAttempts);
        var initialBackoffMs = Math.Max(1, _options.InitialBackoffMs);
        var simulatedTimeouts = Math.Max(0, _options.SimulateTimeoutsBeforeSuccess);
        var succeeded = false;

        try
        {
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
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
                    _logger.LogInformation(
                        "Email delivered on attempt {Attempt}/{MaxAttempts} for idempotency key {IdempotencyKey}",
                        attempt,
                        maxAttempts,
                        key ?? "(none)");
                    return;
                }
                catch (TimeoutException ex) when (attempt < maxAttempts)
                {
                    var delayMs = initialBackoffMs * (1 << (attempt - 1));
                    _logger.LogWarning(
                        ex,
                        "Email attempt {Attempt}/{MaxAttempts} timed out for idempotency key {IdempotencyKey}; retrying in {DelayMs} ms",
                        attempt,
                        maxAttempts,
                        key ?? "(none)",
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
