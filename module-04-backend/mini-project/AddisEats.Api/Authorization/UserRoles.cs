namespace AddisEats.Api.Authorization;

/// <summary>
/// Canonical role names issued in Addis Eats JWT access tokens.
/// </summary>
public static class UserRoles
{
    public const string Customer = "Customer";
    public const string Restaurant = "Restaurant";
    public const string Courier = "Courier";
    public const string Admin = "Admin";
}
