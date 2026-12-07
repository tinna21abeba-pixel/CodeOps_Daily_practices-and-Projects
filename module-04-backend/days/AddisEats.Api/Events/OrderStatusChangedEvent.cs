namespace AddisEats.Api.Events;

using AddisEats.Api.Models;

public sealed record OrderStatusChangedEvent(
    Order Order,
    OrderStatus PreviousStatus,
    OrderStatus NewStatus);
