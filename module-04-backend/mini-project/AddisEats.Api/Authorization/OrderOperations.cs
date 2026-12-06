using AddisEats.Api.Models;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace AddisEats.Api.Authorization;

/// <summary>
/// Resource-based authorization operations evaluated against <see cref="Order"/> instances.
/// </summary>
public static class OrderOperations
{
    public static readonly OperationAuthorizationRequirement Read =
        new() { Name = nameof(Read) };

    public static readonly OperationAuthorizationRequirement Create =
        new() { Name = nameof(Create) };

    public static readonly OperationAuthorizationRequirement Cancel =
        new() { Name = nameof(Cancel) };

    public static readonly OperationAuthorizationRequirement Pay =
        new() { Name = nameof(Pay) };

    public static readonly OperationAuthorizationRequirement ConfirmDelivery =
        new() { Name = nameof(ConfirmDelivery) };

    public static OperationAuthorizationRequirement UpdateStatus(OrderStatus targetStatus) =>
        new OrderStatusAuthorizationRequirement(targetStatus);
}

/// <summary>
/// Authorization requirement carrying the target <see cref="OrderStatus"/> for status updates.
/// </summary>
public sealed class OrderStatusAuthorizationRequirement : OperationAuthorizationRequirement
{
    public OrderStatus TargetStatus { get; }

    public OrderStatusAuthorizationRequirement(OrderStatus targetStatus)
    {
        Name = "UpdateStatus";
        TargetStatus = targetStatus;
    }
}
