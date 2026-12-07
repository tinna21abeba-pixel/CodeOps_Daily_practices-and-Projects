namespace AddisEats.Api.Services;

using System.Globalization;
using System.Net;
using System.Text;
using AddisEats.Api.Common;
using AddisEats.Api.Models;

public class EmailTemplateRenderer : IEmailTemplateRenderer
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
        var htmlTemplate = File.ReadAllText(Path.Combine(_templatesDirectory, "order-confirmed.en.html"), Encoding.UTF8);
        var textTemplate = File.ReadAllText(Path.Combine(_templatesDirectory, "order-confirmed.en.txt"), Encoding.UTF8);

        var deliveryAddress = order.IsDelivery
            ? (order.DeliveryAddress ?? "Delivery address not provided")
            : "Pickup at restaurant";

        var htmlItems = string.Join(
            Environment.NewLine,
            order.Items.Select(i =>
                $"    <li>{i.Quantity} x {WebUtility.HtmlEncode(i.MenuItemName)} - {WebUtility.HtmlEncode(EthiopianFormatting.FormatEtb(i.UnitPrice))}</li>"));

        var textItems = string.Join(
            Environment.NewLine,
            order.Items.Select(i =>
                $"- {i.Quantity} x {i.MenuItemName} - {EthiopianFormatting.FormatEtb(i.UnitPrice)}"));

        var totalFormatted = EthiopianFormatting.FormatEtb(order.TotalAmount);
        var placedAtFormatted = EthiopianFormatting.FormatAddisLocalTime(order.CreatedAt);
        var orderIdText = order.Id.ToString(CultureInfo.InvariantCulture);

        var htmlBody = htmlTemplate
            .Replace("{{CustomerName}}", WebUtility.HtmlEncode(order.CustomerName), StringComparison.Ordinal)
            .Replace("{{OrderId}}", WebUtility.HtmlEncode(orderIdText), StringComparison.Ordinal)
            .Replace("{{RestaurantName}}", WebUtility.HtmlEncode(restaurantName), StringComparison.Ordinal)
            .Replace("{{Items}}", htmlItems, StringComparison.Ordinal)
            .Replace("{{Total}}", WebUtility.HtmlEncode(totalFormatted), StringComparison.Ordinal)
            .Replace("{{PlacedAt}}", WebUtility.HtmlEncode(placedAtFormatted), StringComparison.Ordinal)
            .Replace("{{DeliveryAddress}}", WebUtility.HtmlEncode(deliveryAddress), StringComparison.Ordinal);

        var textBody = textTemplate
            .Replace("{{CustomerName}}", order.CustomerName, StringComparison.Ordinal)
            .Replace("{{OrderId}}", orderIdText, StringComparison.Ordinal)
            .Replace("{{RestaurantName}}", restaurantName, StringComparison.Ordinal)
            .Replace("{{Items}}", textItems, StringComparison.Ordinal)
            .Replace("{{Total}}", totalFormatted, StringComparison.Ordinal)
            .Replace("{{PlacedAt}}", placedAtFormatted, StringComparison.Ordinal)
            .Replace("{{DeliveryAddress}}", deliveryAddress, StringComparison.Ordinal);

        var subject = $"Order #{order.Id} Confirmed - Addis Eats";
        var idempotencyKey = $"order-confirmed:{order.Id}";
        return new EmailMessage(recipientEmail, subject, htmlBody, textBody, idempotencyKey);
    }
}
