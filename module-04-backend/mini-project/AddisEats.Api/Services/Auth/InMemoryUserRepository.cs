using System.Collections.Concurrent;
using AddisEats.Api.Authorization;
using AddisEats.Api.Models;
using Microsoft.AspNetCore.Identity;

namespace AddisEats.Api.Services.Auth;

public class InMemoryUserRepository : IUserRepository
{
    public static readonly Guid Customer1Id = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid Customer2Id = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid Restaurant1OwnerId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid Restaurant2OwnerId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid UnverifiedRestaurantOwnerId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    public static readonly Guid Courier1Id = Guid.Parse("66666666-6666-6666-6666-666666666666");
    public static readonly Guid Courier2Id = Guid.Parse("77777777-7777-7777-7777-777777777777");
    public static readonly Guid AdminId = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private readonly ConcurrentDictionary<string, AppUser> _users =
        new(StringComparer.OrdinalIgnoreCase);

    public InMemoryUserRepository(IPasswordHasher<AppUser> passwordHasher)
    {
        SeedUsers(passwordHasher);
    }

    public bool TryAdd(AppUser user)
    {
        string email = user.Email.Trim();
        user.Email = email;

        return _users.TryAdd(email, user);
    }

    public AppUser? GetByEmail(string email)
    {
        _users.TryGetValue(email.Trim(), out var user);
        return user;
    }

    public AppUser? GetById(Guid id)
    {
        return _users.Values.FirstOrDefault(user => user.Id == id);
    }

    private void SeedUsers(IPasswordHasher<AppUser> passwordHasher)
    {
        var seeded = new (AppUser User, string Password)[]
        {
            (new AppUser
            {
                Id = Customer1Id,
                Name = "Abebe Kebede",
                Email = "customer1@addiseats.et",
                Role = UserRoles.Customer
            }, "Password123!"),
            (new AppUser
            {
                Id = Customer2Id,
                Name = "Tadesse Belay",
                Email = "customer2@addiseats.et",
                Role = UserRoles.Customer
            }, "Password123!"),
            (new AppUser
            {
                Id = Restaurant1OwnerId,
                Name = "Yod Abyssinia Manager",
                Email = "yod@addiseats.et",
                Role = UserRoles.Restaurant,
                RestaurantId = 1,
                IsVerifiedRestaurant = true
            }, "Password123!"),
            (new AppUser
            {
                Id = Restaurant2OwnerId,
                Name = "Kategna Manager",
                Email = "kategna@addiseats.et",
                Role = UserRoles.Restaurant,
                RestaurantId = 2,
                IsVerifiedRestaurant = true
            }, "Password123!"),
            (new AppUser
            {
                Id = UnverifiedRestaurantOwnerId,
                Name = "Sishu Unverified Manager",
                Email = "unverified@addiseats.et",
                Role = UserRoles.Restaurant,
                RestaurantId = 3,
                IsVerifiedRestaurant = false
            }, "Password123!"),
            (new AppUser
            {
                Id = Courier1Id,
                Name = "Dawit Courier",
                Email = "courier1@addiseats.et",
                Role = UserRoles.Courier
            }, "Password123!"),
            (new AppUser
            {
                Id = Courier2Id,
                Name = "Bekele Courier",
                Email = "courier2@addiseats.et",
                Role = UserRoles.Courier
            }, "Password123!"),
            (new AppUser
            {
                Id = AdminId,
                Name = "AddisEats Admin",
                Email = "admin@addiseats.et",
                Role = UserRoles.Admin
            }, "AdminPass123!")
        };

        foreach (var (user, password) in seeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, password);
            TryAdd(user);
        }
    }
}
