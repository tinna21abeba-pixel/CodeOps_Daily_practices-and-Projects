namespace AddisEats.Api.Events;

using AddisEats.Api.Services;

public class OrderPlacedEmailHandler : IDomainEventHandler<OrderPlacedEvent>
{
    private readonly IUserStore _userStore;
    private readonly IEmailTemplateRenderer _emailTemplateRenderer;
    private readonly IEmailSender _emailSender;

    public OrderPlacedEmailHandler(
        IUserStore userStore,
        IEmailTemplateRenderer emailTemplateRenderer,
        IEmailSender emailSender)
    {
        _userStore = userStore;
        _emailTemplateRenderer = emailTemplateRenderer;
        _emailSender = emailSender;
    }

    public async Task HandleAsync(OrderPlacedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var order = domainEvent.Order;
        var customer = order.CustomerId > 0 ? _userStore.GetById(order.CustomerId) : null;
        var recipientEmail = !string.IsNullOrWhiteSpace(customer?.Email)
            ? customer.Email
            : $"customer-{order.CustomerId}@addiseats.et";

        var emailMessage = _emailTemplateRenderer.RenderOrderConfirmed(
            order,
            domainEvent.RestaurantName,
            recipientEmail);

        await _emailSender.SendAsync(emailMessage, cancellationToken);
    }
}
