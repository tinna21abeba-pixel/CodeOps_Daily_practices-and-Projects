using AddisEats.Api.Common;
using AddisEats.Api.Models;

namespace AddisEats.Api.Services;

public interface IRestaurantService
{
    Restaurant? GetById(int id);
    Restaurant? GetByOwnerUserId(int ownerUserId);
    IEnumerable<Restaurant> Search(RestaurantQuery query);
    IEnumerable<Restaurant> Search(string? area = null, int page = 1, int limit = 10);
    Result<MenuItem> AddMenuItem(int restaurantId, CreateMenuItemRequest request);
    (Restaurant Restaurant, MenuItem Item)? GetMenuItem(int menuItemId);
}
