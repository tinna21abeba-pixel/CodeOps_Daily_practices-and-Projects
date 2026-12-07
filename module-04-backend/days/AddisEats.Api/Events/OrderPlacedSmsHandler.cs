namespace AddisEats.Api.Events;

using AddisEats.Api.Services;

public class OrderPlacedSmsHandler : IDomainEventHandler<OrderPlacedEvent>
{
    private readonly ISmsTemplateRenderer _smsTemplateRenderer;
    private readonly ISmsSender _smsSender;

    public OrderPlacedSmsHandler(
        ISmsTemplateRenderer smsTemplateRenderer,
        ISmsSender smsSender)
    {
        _smsTemplateRenderer = smsTemplateRenderer;
        _smsSender = smsSender;
    }

    public async Task HandleAsync(OrderPlacedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var smsMessage = _smsTemplateRenderer.RenderOrderConfirmed(
            domainEvent.Order,
            domainEvent.RestaurantName);

        await _smsSender.SendAsync(smsMessage, cancellationToken);
    }
}
