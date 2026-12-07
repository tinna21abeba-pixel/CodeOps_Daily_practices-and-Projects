namespace AddisEats.Api.Hubs;

using AddisEats.Api.Models;
using AddisEats.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

[Authorize]
public class OrderHub : Hub
{
    private readonly IOrderService _orderService;
    private readonly IAuthorizationService _authorizationService;

    public OrderHub(IOrderService orderService, IAuthorizationService authorizationService)
    {
        _orderService = orderService;
        _authorizationService = authorizationService;
    }

    public static string OrderGroupName(int orderId) => $"order:{orderId}";

    public async Task Watch(int orderId)
    {
        var order = _orderService.GetById(orderId);
        if (order is null)
        {
            throw new HubException($"Order {orderId} was not found.");
        }

        var isAdmin = Context.User?.IsInRole(UserRoles.Admin) ?? false;
        if (!isAdmin)
        {
            var authResult = await _authorizationService.AuthorizeAsync(Context.User!, order, "OrderRead");
            if (!authResult.Succeeded)
            {
                throw new HubException("Forbidden: you are not authorized to watch this order.");
            }
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, OrderGroupName(orderId));
    }
}
