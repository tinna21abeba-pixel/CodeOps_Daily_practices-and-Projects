namespace AddisEats.Api.Models;

public sealed record SmsMessage
{
    public string To { get; }
    public string Body { get; }
    public string? IdempotencyKey { get; }

    public SmsMessage(string to, string body, string? idempotencyKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);

        To = to.Trim();
        Body = body.Trim();
        IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
    }
}
