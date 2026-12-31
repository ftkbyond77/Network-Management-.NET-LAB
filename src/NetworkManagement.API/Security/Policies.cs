using System.Security.Claims;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.API.Security;

public static class Policies
{
    public const string Operator = nameof(Operator);
    public const string Admin = nameof(Admin);
    public const string Collector = nameof(Collector);

    public const string SecurityStampClaim = "stamp";

    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static string GetName(this ClaimsPrincipal user) => user.Identity?.Name ?? "unknown";

    public static readonly string[] OperatorRoles = [nameof(UserRole.Operator), nameof(UserRole.Admin)];
}
