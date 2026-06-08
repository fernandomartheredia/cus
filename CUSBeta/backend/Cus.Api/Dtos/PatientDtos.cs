namespace Cus.Api.Dtos;

public sealed record GuardianRequest(
    string FirstName,
    string LastName,
    string? Dni,
    string Relationship,
    string? Phone,
    string? Email);

public sealed record PatientRequest(
    string? Dni,
    string FirstName,
    string LastName,
    DateOnly BirthDate,
    string Sex,
    string? BirthPlace,
    string? Address,
    string? City,
    string? Province,
    string? Phone,
    string? Email,
    GuardianRequest? Guardian);

public sealed record PatientResponse(
    string Id,
    string? Dni,
    string FirstName,
    string LastName,
    DateOnly BirthDate,
    string Sex,
    string? BirthPlace,
    string? Address,
    string? City,
    string? Province,
    string? Phone,
    string? Email,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
