using System.Security.Claims;
using AddisEats.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace AddisEats.Api.Authorization;

/// <summary>
/// Enforces "Own restaurant" ownership rules when managing <see cref="MenuItem"/> resources.
/// </summary>
public class MenuOwnerHandler :
    AuthorizationHandler<OperationAuthorizationRequirement, MenuItem>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement,
        MenuItem item)
    {
        if (requirement.Name != MenuOperations.Manage.Name ||
            !context.User.IsInRole(UserRoles.Restaurant))
        {
            return Task.CompletedTask;
        }

        var restaurantIdClaim = context.User.FindFirstValue("restaurant_id");
        if (int.TryParse(restaurantIdClaim, out var restaurantId) &&
            item.RestaurantId == restaurantId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
