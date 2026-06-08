using System.Net.Mail;
using Cus.Api.Data;
using Cus.Api.Dtos;
using Cus.Api.Infrastructure;
using Dapper;

namespace Cus.Api.Services;

public sealed class PatientService
{
    private readonly DbConnectionFactory _db;

    public PatientService(DbConnectionFactory db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<PatientResponse>> SearchAsync(string? query)
    {
        await using var connection = _db.CreateConnection();
        var rows = await connection.QueryAsync<PatientRow>("""
            select *
            from patients
            where deleted_at is null
              and (
                @Query is null
                or dni like concat('%', @Query, '%')
                or first_name like concat('%', @Query, '%')
                or last_name like concat('%', @Query, '%')
              )
            order by updated_at desc
            limit 50;
            """, new { Query = string.IsNullOrWhiteSpace(query) ? null : query.Trim() });

        return rows.Select(ToResponse).ToList();
    }

    public async Task<PatientResponse> GetAsync(string id)
    {
        await using var connection = _db.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<PatientRow>(
            "select * from patients where id = @Id and deleted_at is null;",
            new { Id = id });

        return row is null ? throw ApiException.NotFound("Patient not found.") : ToResponse(row);
    }

    public async Task<PatientResponse> CreateAsync(PatientRequest request)
    {
        Validate(request);

        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        if (!string.IsNullOrWhiteSpace(request.Dni))
        {
            var existingId = await connection.ExecuteScalarAsync<string?>(
                "select id from patients where dni = @Dni and deleted_at is null limit 1;",
                new { Dni = request.Dni.Trim() },
                transaction);

            if (existingId is not null)
            {
                throw ApiException.Conflict($"A patient with DNI {request.Dni} already exists.");
            }
        }

        var id = Guid.NewGuid().ToString();
        var now = DateTime.UtcNow;

        await connection.ExecuteAsync("""
            insert into patients
                (id, dni, first_name, last_name, birth_date, sex, birth_place, address, city, province, phone, email, created_at, updated_at)
            values
                (@Id, @Dni, @FirstName, @LastName, @BirthDate, @Sex, @BirthPlace, @Address, @City, @Province, @Phone, @Email, @Now, @Now);
            """, new
        {
            Id = id,
            Dni = NormalizeEmpty(request.Dni),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            BirthDate = request.BirthDate.ToDateTime(TimeOnly.MinValue),
            Sex = request.Sex.Trim(),
            BirthPlace = NormalizeEmpty(request.BirthPlace),
            Address = NormalizeEmpty(request.Address),
            City = NormalizeEmpty(request.City),
            Province = NormalizeEmpty(request.Province),
            Phone = NormalizeEmpty(request.Phone),
            Email = NormalizeEmpty(request.Email),
            Now = now
        }, transaction);

        if (request.Guardian is not null)
        {
            await UpsertGuardianAsync(connection, transaction, id, request.Guardian);
        }

        await transaction.CommitAsync();
        return await GetAsync(id);
    }

    public async Task<PatientResponse> UpdateAsync(string id, PatientRequest request)
    {
        Validate(request);

        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var exists = await connection.ExecuteScalarAsync<int>(
            "select count(*) from patients where id = @Id and deleted_at is null;",
            new { Id = id },
            transaction);

        if (exists == 0)
        {
            throw ApiException.NotFound("Patient not found.");
        }

        if (!string.IsNullOrWhiteSpace(request.Dni))
        {
            var duplicateId = await connection.ExecuteScalarAsync<string?>("""
                select id from patients
                where dni = @Dni and id <> @Id and deleted_at is null
                limit 1;
                """, new { Dni = request.Dni.Trim(), Id = id }, transaction);

            if (duplicateId is not null)
            {
                throw ApiException.Conflict($"Another patient with DNI {request.Dni} already exists.");
            }
        }

        await connection.ExecuteAsync("""
            update patients
            set dni = @Dni,
                first_name = @FirstName,
                last_name = @LastName,
                birth_date = @BirthDate,
                sex = @Sex,
                birth_place = @BirthPlace,
                address = @Address,
                city = @City,
                province = @Province,
                phone = @Phone,
                email = @Email,
                updated_at = utc_timestamp(6)
            where id = @Id;
            """, new
        {
            Id = id,
            Dni = NormalizeEmpty(request.Dni),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            BirthDate = request.BirthDate.ToDateTime(TimeOnly.MinValue),
            Sex = request.Sex.Trim(),
            BirthPlace = NormalizeEmpty(request.BirthPlace),
            Address = NormalizeEmpty(request.Address),
            City = NormalizeEmpty(request.City),
            Province = NormalizeEmpty(request.Province),
            Phone = NormalizeEmpty(request.Phone),
            Email = NormalizeEmpty(request.Email)
        }, transaction);

        if (request.Guardian is not null)
        {
            await UpsertGuardianAsync(connection, transaction, id, request.Guardian);
        }

        await transaction.CommitAsync();
        return await GetAsync(id);
    }

    private static async Task UpsertGuardianAsync(
        MySqlConnector.MySqlConnection connection,
        System.Data.IDbTransaction transaction,
        string patientId,
        GuardianRequest guardian)
    {
        if (string.IsNullOrWhiteSpace(guardian.FirstName) ||
            string.IsNullOrWhiteSpace(guardian.LastName) ||
            string.IsNullOrWhiteSpace(guardian.Relationship))
        {
            throw ApiException.BadRequest("Guardian first name, last name and relationship are required.");
        }

        await connection.ExecuteAsync(
            "delete from patient_guardians where patient_id = @PatientId;",
            new { PatientId = patientId },
            transaction);

        await connection.ExecuteAsync("""
            insert into patient_guardians
                (id, patient_id, first_name, last_name, dni, relationship, phone, email, created_at)
            values
                (@Id, @PatientId, @FirstName, @LastName, @Dni, @Relationship, @Phone, @Email, utc_timestamp(6));
            """, new
        {
            Id = Guid.NewGuid().ToString(),
            PatientId = patientId,
            FirstName = guardian.FirstName.Trim(),
            LastName = guardian.LastName.Trim(),
            Dni = NormalizeEmpty(guardian.Dni),
            Relationship = guardian.Relationship.Trim(),
            Phone = NormalizeEmpty(guardian.Phone),
            Email = NormalizeEmpty(guardian.Email)
        }, transaction);
    }

    private static void Validate(PatientRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.FirstName))
        {
            errors["firstName"] = ["First name is required."];
        }

        if (string.IsNullOrWhiteSpace(request.LastName))
        {
            errors["lastName"] = ["Last name is required."];
        }

        if (request.BirthDate == default || request.BirthDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            errors["birthDate"] = ["Birth date must be valid and cannot be in the future."];
        }

        if (string.IsNullOrWhiteSpace(request.Sex))
        {
            errors["sex"] = ["Sex is required."];
        }

        if (!string.IsNullOrWhiteSpace(request.Email) && !IsValidEmail(request.Email))
        {
            errors["email"] = ["Email format is invalid."];
        }

        if (!string.IsNullOrWhiteSpace(request.Dni) && request.Dni.Trim().Length < 7)
        {
            errors["dni"] = ["DNI must have at least 7 characters."];
        }

        if (errors.Count > 0)
        {
            throw ApiException.BadRequest("Validation failed.", errors);
        }
    }

    private static bool IsValidEmail(string email)
    {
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

    private static string? NormalizeEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static PatientResponse ToResponse(PatientRow row)
        => new(
            row.Id,
            row.Dni,
            row.FirstName,
            row.LastName,
            DateOnly.FromDateTime(row.BirthDate),
            row.Sex,
            row.BirthPlace,
            row.Address,
            row.City,
            row.Province,
            row.Phone,
            row.Email,
            new DateTimeOffset(DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc)),
            new DateTimeOffset(DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc)));

    private sealed class PatientRow
    {
        public string Id { get; init; } = "";
        public string? Dni { get; init; }
        public string FirstName { get; init; } = "";
        public string LastName { get; init; } = "";
        public DateTime BirthDate { get; init; }
        public string Sex { get; init; } = "";
        public string? BirthPlace { get; init; }
        public string? Address { get; init; }
        public string? City { get; init; }
        public string? Province { get; init; }
        public string? Phone { get; init; }
        public string? Email { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime UpdatedAt { get; init; }
    }
}
