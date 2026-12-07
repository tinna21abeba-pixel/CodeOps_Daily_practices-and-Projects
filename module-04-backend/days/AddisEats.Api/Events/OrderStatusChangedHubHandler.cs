namespace AddisEats.Api.Events;

using AddisEats.Api.Hubs;
using AddisEats.Api.Models;
using AddisEats.Api.Services;
using Microsoft.AspNetCore.SignalR;

public class OrderStatusChangedHubHandler : IDomainEventHandler<OrderStatusChangedEvent>
{
    private readonly IHubContext<OrderHub> _hubContext;
    private readonly IClock _clock;

    public OrderStatusChangedHubHandler(IHubContext<OrderHub> hubContext, IClock clock)
    {
        _hubContext = hubContext;
        _clock = clock;
    }

    public async Task HandleAsync(OrderStatusChangedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var dto = new OrderStatusUpdateDto(
            domainEvent.Order.Id,
            domainEvent.NewStatus,
            domainEvent.PreviousStatus,
            _clock.UtcNow);

        await _hubContext.Clients
            .Group(OrderHub.OrderGroupName(domainEvent.Order.Id))
            .SendAsync("OrderStatusChanged", dto, cancellationToken);
    }
}
