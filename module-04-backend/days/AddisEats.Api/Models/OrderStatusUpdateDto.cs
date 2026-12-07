namespace AddisEats.Api.Models;

public sealed record OrderStatusUpdateDto(
    int OrderId,
    OrderStatus Status,
    OrderStatus PreviousStatus,
    DateTime UpdatedAtUtc);
