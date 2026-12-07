namespace AddisEats.Api.Services;

using AddisEats.Api.Models;

public interface IEmailTemplateRenderer
{
    EmailMessage RenderOrderConfirmed(Order order, string restaurantName, string recipientEmail);
}
