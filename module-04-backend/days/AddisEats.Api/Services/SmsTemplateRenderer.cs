namespace AddisEats.Api.Services;

using System.Globalization;
using System.Text;
using AddisEats.Api.Common;
using AddisEats.Api.Models;

public class SmsTemplateRenderer : ISmsTemplateRenderer
{
    private readonly string _templatesDirectory;

    public SmsTemplateRenderer(IHostEnvironment environment)
    {
        var contentRootTemplates = Path.Combine(environment.ContentRootPath, "SmsTemplates");
        _templatesDirectory = Directory.Exists(contentRootTemplates)
            ? contentRootTemplates
            : Path.Combine(AppContext.BaseDirectory, "SmsTemplates");
    }

    public SmsMessage RenderOrderConfirmed(Order order, string restaurantName)
    {
        var template = File.ReadAllText(Path.Combine(_templatesDirectory, "order-confirmed.en.txt"), Encoding.UTF8);
        var totalFormatted = EthiopianFormatting.FormatEtb(order.TotalAmount);
        var placedAtFormatted = EthiopianFormatting.FormatAddisLocalTime(order.CreatedAt);
        var orderIdText = order.Id.ToString(CultureInfo.InvariantCulture);

        var body = template
            .Replace("{{OrderId}}", orderIdText, StringComparison.Ordinal)
            .Replace("{{RestaurantName}}", restaurantName, StringComparison.Ordinal)
            .Replace("{{Total}}", totalFormatted, StringComparison.Ordinal)
            .Replace("{{PlacedAt}}", placedAtFormatted, StringComparison.Ordinal)
            .Trim();

        var idempotencyKey = $"order-confirmed-sms:{order.Id}";
        return new SmsMessage(order.CustomerPhone, body, idempotencyKey);
    }
}
