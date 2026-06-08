namespace Cus.Api.Dtos;

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record BootstrapRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Dni,
    string LicenseNumber,
    string LicenseProvince,
    string? Specialty,
    string? Phone);

public sealed record AuthUserResponse(
    string Id,
    string Email,
    string Role,
    string? DoctorId,
    string? DisplayName);

public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    AuthUserResponse User);
