namespace AddisEats.Api.Services;

using AddisEats.Api.Models;

public interface ISmsSender
{
    Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default);
}
