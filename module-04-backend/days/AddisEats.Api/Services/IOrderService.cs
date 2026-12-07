namespace AddisEats.Api.Services;

using AddisEats.Api.Common;
using AddisEats.Api.Models;

public interface IOrderService
{
    Order? GetById(int id);
    IEnumerable<Order> GetAll();
    Task<Result<Order>> PlaceAsync(CreateOrderRequest request, int customerId = 0, CancellationToken cancellationToken = default);
    Result<Order> UpdateStatus(int id, OrderStatus status);
}
