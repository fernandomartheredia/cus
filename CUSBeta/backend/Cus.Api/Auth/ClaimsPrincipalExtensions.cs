using System.Security.Claims;

namespace Cus.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static string GetUserId(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue("sub")
            ?? throw new InvalidOperationException("User id claim is missing.");

    public static string? GetDoctorId(this ClaimsPrincipal user)
        => user.FindFirstValue("doctor_id");

    public static string GetRole(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.Role)
            ?? throw new InvalidOperationException("Role claim is missing.");

    public static string? GetEmail(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.Email);
}
