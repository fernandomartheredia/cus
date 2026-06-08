using Cus.Api.Auth;
using Cus.Api.Dtos;
using Cus.Api.Services;
using Microsoft.AspNetCore.Authorization;

namespace Cus.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapGet("/bootstrap-status", async (AuthService authService) =>
        {
            var hasUsers = await authService.HasUsersAsync();
            return Results.Ok(new { bootstrapAvailable = !hasUsers });
        });

        group.MapPost("/bootstrap", async (
            BootstrapRequest request,
            AuthService authService,
            AuditService auditService,
            HttpContext context) =>
        {
            var response = await authService.BootstrapAsync(request, context);
            await auditService.WriteAsync(response.User.Id, "User", response.User.Id, "BootstrapAdminCreated", context);
            return Results.Ok(response);
        });

        group.MapPost("/login", async (
            LoginRequest request,
            AuthService authService,
            AuditService auditService,
            HttpContext context) =>
        {
            var response = await authService.LoginAsync(request, context);
            await auditService.WriteAsync(response.User.Id, "User", response.User.Id, "Login", context);
            return Results.Ok(response);
        });

        group.MapPost("/refresh", async (
            RefreshTokenRequest request,
            AuthService authService,
            HttpContext context) =>
        {
            var response = await authService.RefreshAsync(request, context);
            return Results.Ok(response);
        });

        group.MapGet("/me", [Authorize] (HttpContext context) =>
        {
            var user = context.User;
            return Results.Ok(new
            {
                id = user.GetUserId(),
                email = user.GetEmail(),
                role = user.GetRole(),
                doctorId = user.GetDoctorId()
            });
        });

        return app;
    }
}
