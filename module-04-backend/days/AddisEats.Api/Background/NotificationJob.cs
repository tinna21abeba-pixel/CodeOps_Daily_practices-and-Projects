namespace AddisEats.Api.Background;

using AddisEats.Api.Models;

/// <summary>
/// Represents an asynchronous notification job processed by <see cref="NotificationWorker"/>.
/// </summary>
public sealed record OrderConfirmationEmailJob(
    Order Order,
    string RestaurantName);
