using System.Security.Claims;
using AddisEats.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace AddisEats.Api.Authorization;

/// <summary>
/// Enforces "Assigned only" courier access for reading and advancing delivery status of <see cref="Order"/> resources.
/// </summary>
public class CourierOrderHandler :
    AuthorizationHandler<OperationAuthorizationRequirement, Order>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement,
        Order order)
    {
        if (!context.User.IsInRole(UserRoles.Courier))
        {
            return Task.CompletedTask;
        }

        var userId = context.User.FindFirstValue("sub")
            ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userId, out var courierId) ||
            !order.CourierId.HasValue ||
            order.CourierId.Value != courierId)
        {
            return Task.CompletedTask;
        }

        if (requirement.Name == OrderOperations.Read.Name ||
            requirement.Name == OrderOperations.ConfirmDelivery.Name)
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        if (requirement is OrderStatusAuthorizationRequirement
            {
                TargetStatus: OrderStatus.Delivering or OrderStatus.Delivered
            })
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
