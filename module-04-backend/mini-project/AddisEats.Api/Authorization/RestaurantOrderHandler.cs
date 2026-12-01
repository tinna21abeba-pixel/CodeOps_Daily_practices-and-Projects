using System.Security.Claims;
using AddisEats.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace AddisEats.Api.Authorization;

/// <summary>
/// Enforces "Own restaurant" rules for restaurant accounts operating on <see cref="Order"/> resources.
/// </summary>
public class RestaurantOrderHandler :
    AuthorizationHandler<OperationAuthorizationRequirement, Order>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement,
        Order order)
    {
        if (!context.User.IsInRole(UserRoles.Restaurant))
        {
            return Task.CompletedTask;
        }

        if (requirement.Name != OrderOperations.Read.Name &&
            requirement.Name != OrderOperations.Cancel.Name &&
            requirement is not OrderStatusAuthorizationRequirement)
        {
            return Task.CompletedTask;
        }

        var restaurantIdClaim = context.User.FindFirstValue("restaurant_id");
        if (int.TryParse(restaurantIdClaim, out var restaurantId) &&
            order.RestaurantId == restaurantId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
