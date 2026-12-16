namespace AddisEats.Api.Models;

public sealed record EmailMessage
{
    public string To { get; }
    public string Subject { get; }
    public string HtmlBody { get; }
    public string TextBody { get; }
    public string? IdempotencyKey { get; }

    public EmailMessage(
        string to,
        string subject,
        string htmlBody,
        string textBody,
        string? idempotencyKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(htmlBody);
        ArgumentException.ThrowIfNullOrWhiteSpace(textBody);

        To = to.Trim();
        Subject = subject.Trim();
        HtmlBody = htmlBody;
        TextBody = textBody;
        IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
    }
}
