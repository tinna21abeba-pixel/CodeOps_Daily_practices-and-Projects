namespace AddisEats.Api.Services;

using AddisEats.Api.Models;

public interface ISmsTemplateRenderer
{
    SmsMessage RenderOrderConfirmed(Order order, string restaurantName);
}
