namespace AddisEats.Api.Services;

using AddisEats.Api.Common;
using AddisEats.Api.Data;
using AddisEats.Api.Events;
using AddisEats.Api.Models;
using Microsoft.Extensions.Logging;

public class OrderService : IOrderService
{
    private static readonly List<Order> _orders = new()
    {
        new Order
        {
            Id = 1,
            RestaurantId = 1,
            CustomerId = 1,
            CustomerName = "Abebe Kebede",
            CustomerPhone = "+251911234567",
            DeliveryAddress = "Bole Road, House 102",
            IsDelivery = true,
            DeliveryFee = 80.00m,
            TotalAmount = 530.00m,
            Status = OrderStatus.Preparing,
            SpecialInstructions = null,
            CreatedAt = new DateTime(2026, 11, 22, 20, 0, 0, DateTimeKind.Utc),
            Items = new List<OrderItem>
            {
                new OrderItem { MenuItemId = 101, MenuItemName = "Doro Wat", UnitPrice = 450.00m, Quantity = 1 }
            }
        },
        new Order
        {
            Id = 2,
            RestaurantId = 2,
            CustomerId = 4,
            CustomerName = "Tadesse Belay",
            CustomerPhone = "+251911234568",
            DeliveryAddress = "Kazanchis, House 204",
            IsDelivery = true,
            DeliveryFee = 90.00m,
            TotalAmount = 470.00m,
            Status = OrderStatus.Delivered,
            SpecialInstructions = null,
            CreatedAt = new DateTime(2026, 11, 22, 19, 0, 0, DateTimeKind.Utc),
            Items = new List<OrderItem>
            {
                new OrderItem { MenuItemId = 201, MenuItemName = "Shiro Tegabino", UnitPrice = 180.00m, Quantity = 1 }
            }
        }
    };

    private readonly IRestaurantService _restaurantService;
    private readonly IUserStore _userStore;
    private readonly IDomainEventDispatcher _eventDispatcher;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        IRestaurantService restaurantService,
        IUserStore userStore,
        IDomainEventDispatcher eventDispatcher,
        ILogger<OrderService> logger)
    {
        _restaurantService = restaurantService;
        _userStore = userStore;
        _eventDispatcher = eventDispatcher;
        _logger = logger;
    }

    public Order? GetById(int id)
    {
        _logger.LogDebug("Fetching order {OrderId}", id);
        var order = _orders.FirstOrDefault(o => o.Id == id);
        if (order == null)
        {
            _logger.LogWarning("Order {OrderId} was not found", id);
        }

        return order;
    }

    public IEnumerable<Order> GetAll()
    {
        _logger.LogDebug("Fetching all orders; current count is {OrderCount}", _orders.Count);
        return _orders;
    }

    public async Task<Result<Order>> PlaceAsync(CreateOrderRequest request, int customerId = 0, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug(
            "Placing order for restaurant {RestaurantId} with {ItemCount} line items",
            request.RestaurantId,
            request.Items?.Count ?? 0);

        var restaurant = _restaurantService.GetById(request.RestaurantId);
        if (restaurant == null)
        {
            _logger.LogWarning("Order placement failed: restaurant {RestaurantId} not found", request.RestaurantId);
            return Result<Order>.Failure(Error.RestaurantNotFound(request.RestaurantId));
        }

        if (restaurant.Menu == null || restaurant.Menu.Count == 0)
        {
            _logger.LogWarning("Order placement failed: restaurant {RestaurantId} ({RestaurantName}) is closed", restaurant.Id, restaurant.Name);
            return Result<Order>.Failure(Error.RestaurantClosed(restaurant.Name));
        }

        if (request.Items == null || request.Items.Count == 0)
        {
            _logger.LogWarning("Order placement failed: order for restaurant {RestaurantId} contained no items", request.RestaurantId);
            return Result<Order>.Failure(Error.AmountInvalid("Order must contain at least one item."));
        }

        decimal itemsTotal = 0m;
        var orderItems = new List<OrderItem>();

        foreach (var itemReq in request.Items)
        {
            var menuItem = restaurant.Menu.FirstOrDefault(m => m.Id == itemReq.MenuItemId);
            if (menuItem == null)
            {
                _logger.LogWarning("Order placement failed: menu item {MenuItemId} does not belong to restaurant {RestaurantId}", itemReq.MenuItemId, restaurant.Id);
                return Result<Order>.Failure(Error.AmountInvalid($"Menu item with ID {itemReq.MenuItemId} does not belong to restaurant '{restaurant.Name}'."));
            }

            if (itemReq.Quantity <= 0)
            {
                _logger.LogWarning("Order placement failed: invalid quantity {Quantity} for menu item {MenuItemId}", itemReq.Quantity, itemReq.MenuItemId);
                return Result<Order>.Failure(Error.AmountInvalid("Item quantity must be greater than zero."));
            }

            itemsTotal += menuItem.Price * itemReq.Quantity;
            orderItems.Add(new OrderItem
            {
                MenuItemId = menuItem.Id,
                MenuItemName = menuItem.Name,
                UnitPrice = menuItem.Price,
                Quantity = itemReq.Quantity
            });
        }

        if (itemsTotal <= 0m)
        {
            _logger.LogWarning("Order placement failed: calculated food total {ItemsTotal} ETB is not positive", itemsTotal);
            return Result<Order>.Failure(Error.AmountInvalid("Calculated food total must be greater than zero ETB."));
        }

        decimal deliveryFee = request.IsDelivery ? restaurant.DeliveryFee : 0m;
        decimal tip = request.TipEtb ?? 0m;
        decimal totalEtb = itemsTotal + deliveryFee + tip;

        var customer = customerId > 0 ? _userStore.GetById(customerId) : null;
        var customerName = !string.IsNullOrWhiteSpace(customer?.Name)
            ? customer.Name
            : request.CustomerName;

        int nextId = _orders.Count > 0 ? _orders.Max(o => o.Id) + 1 : 1;
        var order = new Order
        {
            Id = nextId,
            RestaurantId = request.RestaurantId,
            CustomerId = customerId,
            CustomerName = customerName,
            CustomerPhone = request.CustomerPhone,
            DeliveryAddress = request.DeliveryAddress,
            IsDelivery = request.IsDelivery,
            DeliveryFee = deliveryFee,
            TipEtb = request.TipEtb,
            Items = orderItems,
            TotalAmount = totalEtb,
            Status = OrderStatus.Pending,
            SpecialInstructions = request.SpecialInstructions,
            CreatedAt = DateTime.UtcNow
        };

        _orders.Add(order);
        _logger.LogInformation(
            "Order {OrderId} placed for restaurant {RestaurantId} with {ItemCount} items totaling {TotalAmount} ETB",
            order.Id,
            order.RestaurantId,
            order.Items.Count,
            order.TotalAmount);

        await _eventDispatcher.PublishAsync(new OrderPlacedEvent(order, restaurant.Name), cancellationToken);

        return Result<Order>.Success(order);
    }

    public async Task<Result<Order>> UpdateStatusAsync(int id, OrderStatus status, CancellationToken cancellationToken = default)
    {
        var order = _orders.FirstOrDefault(o => o.Id == id);
        if (order == null)
        {
            _logger.LogWarning("Cannot update status: order {OrderId} was not found", id);
            return Result<Order>.Failure(Error.OrderNotFound(id));
        }

        if (order.Status == OrderStatus.Delivered && status == OrderStatus.Cancelled)
        {
            _logger.LogWarning("Cannot cancel order {OrderId}: already delivered", id);
            return Result<Order>.Failure(Error.OrderAlreadyDelivered(id));
        }

        var previousStatus = order.Status;
        order.Status = status;
        _logger.LogInformation(
            "Order {OrderId} status updated from {PreviousStatus} to {NewStatus}",
            order.Id,
            previousStatus,
            order.Status);

        await _eventDispatcher.PublishAsync(
            new OrderStatusChangedEvent(order, previousStatus, order.Status),
            cancellationToken);

        return Result<Order>.Success(order);
    }
}
 implement AI-powered complaint classification with validation, caching, fallback, and PII protection