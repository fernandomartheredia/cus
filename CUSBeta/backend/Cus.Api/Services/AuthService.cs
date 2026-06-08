using System.Net.Mail;
using Cus.Api.Data;
using Cus.Api.Domain;
using Cus.Api.Dtos;
using Cus.Api.Infrastructure;
using Dapper;
using Microsoft.Extensions.Options;

namespace Cus.Api.Services;

public sealed class AuthService
{
    private readonly DbConnectionFactory _db;
    private readonly PasswordHasher _passwordHasher;
    private readonly TokenService _tokenService;
    private readonly JwtOptions _jwtOptions;

    public AuthService(
        DbConnectionFactory db,
        PasswordHasher passwordHasher,
        TokenService tokenService,
        IOptions<JwtOptions> jwtOptions)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _jwtOptions = jwtOptions.Value;
    }

    public async Task<bool> HasUsersAsync()
    {
        await using var connection = _db.CreateConnection();
        var count = await connection.ExecuteScalarAsync<int>("select count(*) from users where deleted_at is null;");
        return count > 0;
    }

    public async Task<TokenResponse> BootstrapAsync(BootstrapRequest request, HttpContext httpContext)
    {
        ValidateBootstrap(request);

        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();

        await using var transaction = await connection.BeginTransactionAsync();
        var hasUsers = await connection.ExecuteScalarAsync<int>(
            "select count(*) from users where deleted_at is null;",
            transaction: transaction);

        if (hasUsers > 0)
        {
            throw ApiException.Conflict("Bootstrap is only available before the first user exists.");
        }

        var userId = Guid.NewGuid().ToString();
        var doctorId = Guid.NewGuid().ToString();
        var now = DateTime.UtcNow;

        await connection.ExecuteAsync("""
            insert into users (id, email, password_hash, role, status, created_at, updated_at)
            values (@Id, @Email, @PasswordHash, @Role, 'Active', @Now, @Now);
            """, new
        {
            Id = userId,
            Email = request.Email.Trim().ToLowerInvariant(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            Role = Roles.Admin,
            Now = now
        }, transaction);

        await connection.ExecuteAsync("""
            insert into doctors
                (id, user_id, first_name, last_name, dni, license_number, license_province, specialty, phone, created_at, updated_at)
            values
                (@Id, @UserId, @FirstName, @LastName, @Dni, @LicenseNumber, @LicenseProvince, @Specialty, @Phone, @Now, @Now);
            """, new
        {
            Id = doctorId,
            UserId = userId,
            request.FirstName,
            request.LastName,
            request.Dni,
            request.LicenseNumber,
            request.LicenseProvince,
            request.Specialty,
            request.Phone,
            Now = now
        }, transaction);

        await transaction.CommitAsync();

        var user = new AuthUserResponse(
            userId,
            request.Email.Trim().ToLowerInvariant(),
            Roles.Admin,
            doctorId,
            $"{request.FirstName.Trim()} {request.LastName.Trim()}");

        return await CreateTokenPairAsync(user, httpContext);
    }

    public async Task<TokenResponse> LoginAsync(LoginRequest request, HttpContext httpContext)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw ApiException.BadRequest("Email and password are required.");
        }

        await using var connection = _db.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<UserLoginRow>("""
            select
                u.id,
                u.email,
                u.password_hash as password_hash,
                u.role,
                u.status,
                d.id as doctor_id,
                concat(d.first_name, ' ', d.last_name) as display_name
            from users u
            left join doctors d on d.user_id = u.id
            where u.email = @Email and u.deleted_at is null
            limit 1;
            """, new { Email = request.Email.Trim().ToLowerInvariant() });

        if (row is null || row.Status != "Active" || !_passwordHasher.Verify(request.Password, row.PasswordHash))
        {
            throw ApiException.Unauthorized("Invalid credentials.");
        }

        await connection.ExecuteAsync(
            "update users set last_login_at = utc_timestamp(6), updated_at = utc_timestamp(6) where id = @Id;",
            new { row.Id });

        var user = new AuthUserResponse(row.Id, row.Email, row.Role, row.DoctorId, row.DisplayName);
        return await CreateTokenPairAsync(user, httpContext);
    }

    public async Task<TokenResponse> RefreshAsync(RefreshTokenRequest request, HttpContext httpContext)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw ApiException.Unauthorized("Refresh token is required.");
        }

        string tokenHash;
        try
        {
            tokenHash = PasswordHasher.HashOpaqueToken(request.RefreshToken);
        }
        catch (FormatException)
        {
            throw ApiException.Unauthorized("Invalid refresh token.");
        }

        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var row = await connection.QuerySingleOrDefaultAsync<RefreshTokenRow>("""
            select
                rt.id,
                rt.user_id,
                u.email,
                u.role,
                d.id as doctor_id,
                concat(d.first_name, ' ', d.last_name) as display_name
            from refresh_tokens rt
            join users u on u.id = rt.user_id
            left join doctors d on d.user_id = u.id
            where rt.token_hash = @TokenHash
              and rt.revoked_at is null
              and rt.expires_at > utc_timestamp(6)
              and u.deleted_at is null
              and u.status = 'Active'
            limit 1;
            """, new { TokenHash = tokenHash }, transaction);

        if (row is null)
        {
            throw ApiException.Unauthorized("Invalid refresh token.");
        }

        await connection.ExecuteAsync(
            "update refresh_tokens set revoked_at = utc_timestamp(6) where id = @Id;",
            new { row.Id },
            transaction);

        await transaction.CommitAsync();

        var user = new AuthUserResponse(row.UserId, row.Email, row.Role, row.DoctorId, row.DisplayName);
        return await CreateTokenPairAsync(user, httpContext);
    }

    private async Task<TokenResponse> CreateTokenPairAsync(AuthUserResponse user, HttpContext httpContext)
    {
        var (accessToken, accessExpiresAt) = _tokenService.CreateAccessToken(user);
        var refreshToken = PasswordHasher.NewOpaqueToken();
        var refreshHash = PasswordHasher.HashOpaqueToken(refreshToken);
        var refreshExpires = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenDays);

        await using var connection = _db.CreateConnection();
        await connection.ExecuteAsync("""
            insert into refresh_tokens
                (id, user_id, token_hash, expires_at, ip_address, user_agent, created_at)
            values
                (@Id, @UserId, @TokenHash, @ExpiresAt, @IpAddress, @UserAgent, utc_timestamp(6));
            """, new
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAt = refreshExpires,
            IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = httpContext.Request.Headers.UserAgent.ToString()
        });

        return new TokenResponse(accessToken, refreshToken, accessExpiresAt, user);
    }

    private static void ValidateBootstrap(BootstrapRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (!IsValidEmail(request.Email))
        {
            errors["email"] = ["A valid email is required."];
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 10)
        {
            errors["password"] = ["Password must have at least 10 characters."];
        }

        if (string.IsNullOrWhiteSpace(request.FirstName))
        {
            errors["firstName"] = ["First name is required."];
        }

        if (string.IsNullOrWhiteSpace(request.LastName))
        {
            errors["lastName"] = ["Last name is required."];
        }

        if (string.IsNullOrWhiteSpace(request.Dni))
        {
            errors["dni"] = ["DNI is required."];
        }

        if (string.IsNullOrWhiteSpace(request.LicenseNumber))
        {
            errors["licenseNumber"] = ["Medical license number is required."];
        }

        if (errors.Count > 0)
        {
            throw ApiException.BadRequest("Validation failed.", errors);
        }
    }

    private static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        try
        {
            _ = new MailAddress(email);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private sealed class UserLoginRow
    {
        public string Id { get; init; } = "";
        public string Email { get; init; } = "";
        public string PasswordHash { get; init; } = "";
        public string Role { get; init; } = "";
        public string Status { get; init; } = "";
        public string? DoctorId { get; init; }
        public string? DisplayName { get; init; }
    }

    private sealed class RefreshTokenRow
    {
        public string Id { get; init; } = "";
        public string UserId { get; init; } = "";
        public string Email { get; init; } = "";
        public string Role { get; init; } = "";
        public string? DoctorId { get; init; }
        public string? DisplayName { get; init; }
    }
}
