using System.Security.Claims;
using KingsKitchen.Api.Models;

namespace KingsKitchen.Api.Helpers;

public static class ClaimsExtensions
{
    public static string UserId(this ClaimsPrincipal user) =>
        user.FindFirstValue("sub") ?? throw new InvalidOperationException("Token has no user id.");

    public static string UserEmail(this ClaimsPrincipal user) => user.FindFirstValue("email") ?? string.Empty;

    public static string UserName(this ClaimsPrincipal user) => user.FindFirstValue("name") ?? string.Empty;

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(Roles.Admin);
}