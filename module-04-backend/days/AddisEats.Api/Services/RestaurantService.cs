using AddisEats.Api.Common;
using AddisEats.Api.Data;
using AddisEats.Api.Models;
using Microsoft.Extensions.Logging;

namespace AddisEats.Api.Services;

public class RestaurantService : IRestaurantService
{
    private readonly List<Restaurant> _restaurants = SeedData.Restaurants;
    private readonly ILogger<RestaurantService> _logger;

    public RestaurantService(ILogger<RestaurantService> logger)
    {
        _logger = logger;
    }

    public Restaurant? GetById(int id)
    {
        _logger.LogDebug("Looking up restaurant {RestaurantId}", id);
        var restaurant = _restaurants.FirstOrDefault(r => r.Id == id);
        if (restaurant == null)
        {
            _logger.LogWarning("Restaurant {RestaurantId} was not found", id);
        }

        return restaurant;
    }

    public Restaurant? GetByOwnerUserId(int ownerUserId)
    {
        return _restaurants.FirstOrDefault(r => r.OwnerUserId == ownerUserId);
    }

    public IEnumerable<Restaurant> Search(RestaurantQuery query)
    {
        _logger.LogDebug(
            "Searching restaurants with Area {Area}, MaxFeeEtb {MaxFeeEtb}, Page {Page}, Limit {Limit}",
            query.Area,
            query.MaxFeeEtb,
            query.Page,
            query.Limit);

        var result = _restaurants.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(query.Name))
        {
            result = result.Where(r => r.Name.Contains(query.Name, StringComparison.OrdinalIgnoreCase));
        }

        if (query.Areas != null && query.Areas.Count > 0)
        {
            result = result.Where(r => query.Areas.Any(a => r.Area.Equals(a, StringComparison.OrdinalIgnoreCase)));
        }
        else if (!string.IsNullOrWhiteSpace(query.Area))
        {
            result = result.Where(r => r.Area.Equals(query.Area, StringComparison.OrdinalIgnoreCase));
        }

        if (query.MaxFeeEtb.HasValue)
        {
            result = result.Where(r => r.DeliveryFee <= query.MaxFeeEtb.Value);
        }

        int page = query.Page < 1 ? 1 : query.Page;
        int limit = query.Limit;

        var matches = result
            .OrderBy(r => r.Id)
            .Skip((page - 1) * limit)
            .Take(limit)
            .ToList();

        _logger.LogDebug("Restaurant search returned {ResultCount} matches", matches.Count);
        return matches;
    }

    public IEnumerable<Restaurant> Search(string? area = null, int page = 1, int limit = 10)
    {
        return Search(new RestaurantQuery { Area = area, Page = page, Limit = limit });
    }

    public Result<MenuItem> AddMenuItem(int restaurantId, CreateMenuItemRequest request)
    {
        var restaurant = GetById(restaurantId);
        if (restaurant == null)
        {
            return Result<MenuItem>.Failure(Error.RestaurantNotFound(restaurantId));
        }

        int nextMenuItemId = _restaurants
            .SelectMany(r => r.Menu)
            .Select(m => m.Id)
            .DefaultIfEmpty(restaurantId * 100)
            .Max() + 1;

        var item = new MenuItem
        {
            Id = nextMenuItemId,
            Name = request.Name.Trim(),
            Category = request.Category.Trim(),
            Price = request.Price
        };

        restaurant.Menu.Add(item);
        _logger.LogInformation(
            "Menu item {MenuItemId} added to restaurant {RestaurantId}",
            item.Id,
            restaurantId);

        return Result<MenuItem>.Success(item);
    }

    public (Restaurant Restaurant, MenuItem Item)? GetMenuItem(int menuItemId)
    {
        foreach (var restaurant in _restaurants)
        {
            var item = restaurant.Menu.FirstOrDefault(m => m.Id == menuItemId);
            if (item is not null)
            {
                return (restaurant, item);
            }
        }

        return null;
    }
}
