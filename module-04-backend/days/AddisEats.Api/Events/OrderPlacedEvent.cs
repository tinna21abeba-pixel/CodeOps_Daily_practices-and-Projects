namespace AddisEats.Api.Events;

using AddisEats.Api.Models;

public sealed record OrderPlacedEvent(Order Order, string RestaurantName);
