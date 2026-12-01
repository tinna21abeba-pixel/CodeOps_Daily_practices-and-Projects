using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace AddisEats.Api.Authorization;

/// <summary>
/// Resource-based authorization operations evaluated against <see cref="Models.MenuItem"/> instances.
/// </summary>
public static class MenuOperations
{
    public static readonly OperationAuthorizationRequirement Manage =
        new() { Name = nameof(Manage) };
}
