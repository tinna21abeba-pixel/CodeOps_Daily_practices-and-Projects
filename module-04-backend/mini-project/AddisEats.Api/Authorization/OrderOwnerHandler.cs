using System.Security.Claims;
using AddisEats.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace AddisEats.Api.Authorization;

/// <summary>
/// Enforces "Own only" customer ownership rules for <see cref="Order"/> operations.
/// </summary>
public class OrderOwnerHandler :
    AuthorizationHandler<OperationAuthorizationRequirement, Order>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement,
        Order order)
    {
        if (!context.User.IsInRole(UserRoles.Customer))
        {
            return Task.CompletedTask;
        }

        if (requirement.Name != OrderOperations.Read.Name &&
            requirement.Name != OrderOperations.Create.Name &&
            requirement.Name != OrderOperations.Cancel.Name &&
            requirement.Name != OrderOperations.Pay.Name)
        {
            return Task.CompletedTask;
        }

        var userId = context.User.FindFirstValue("sub")
            ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (Guid.TryParse(userId, out var customerId) &&
            order.CustomerId == customerId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
