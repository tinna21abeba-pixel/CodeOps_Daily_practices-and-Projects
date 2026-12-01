using AddisEats.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace AddisEats.Api.Authorization;

/// <summary>
/// Grants administrators full read, cancellation, and status-update access across <see cref="Order"/> resources.
/// </summary>
public class AdminOrderHandler :
    AuthorizationHandler<OperationAuthorizationRequirement, Order>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OperationAuthorizationRequirement requirement,
        Order order)
    {
        if (!context.User.IsInRole(UserRoles.Admin))
        {
            return Task.CompletedTask;
        }

        if (requirement.Name == OrderOperations.Read.Name ||
            requirement.Name == OrderOperations.Cancel.Name ||
            requirement is OrderStatusAuthorizationRequirement)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
