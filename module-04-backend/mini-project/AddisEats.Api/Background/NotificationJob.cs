namespace AddisEats.Api.Background;

using AddisEats.Api.Models;

public sealed record OrderConfirmationNotificationJob(
    Order Order,
    string RestaurantName);
