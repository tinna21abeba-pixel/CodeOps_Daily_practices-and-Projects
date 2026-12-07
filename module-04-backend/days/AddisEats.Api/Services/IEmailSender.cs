namespace AddisEats.Api.Services;

using AddisEats.Api.Models;

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
