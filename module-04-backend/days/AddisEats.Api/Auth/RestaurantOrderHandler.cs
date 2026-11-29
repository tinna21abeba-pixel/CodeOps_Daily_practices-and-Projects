namespace AddisEats.Api.Auth;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AddisEats.Api.Models;
using AddisEats.Api.Services;
using Microsoft.AspNetCore.Authorization;

public class RestaurantOrderHandler : AuthorizationHandler<OrderReadRequirement, Order>
{
    private readonly IRestaurantService _restaurantService;

    public RestaurantOrderHandler(IRestaurantService restaurantService)
    {
        _restaurantService = restaurantService;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OrderReadRequirement requirement,
        Order resource)
    {
        if (!context.User.IsInRole(UserRoles.Restaurant))
        {
            return Task.CompletedTask;
        }

        var userIdValue = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userIdValue, out var userId))
        {
            return Task.CompletedTask;
        }

        var restaurant = _restaurantService.GetById(resource.RestaurantId);
        if (restaurant is not null && restaurant.OwnerUserId == userId)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
