using System.Text.Json;

namespace Cus.Api.Dtos;

public sealed record CusFormCreateRequest(
    string PatientId,
    string? TemplateId,
    DateOnly IssueDate,
    DateOnly? ValidUntil,
    Dictionary<string, JsonElement> ClinicalData,
    string? Observations,
    string AptitudeStatus);

public sealed record CusFormUpdateRequest(
    DateOnly IssueDate,
    DateOnly? ValidUntil,
    Dictionary<string, JsonElement> ClinicalData,
    string? Observations,
    string AptitudeStatus);

public sealed record CusFormResponse(
    string Id,
    string TemplateId,
    string PatientId,
    string DoctorId,
    string Status,
    DateOnly IssueDate,
    DateOnly? ValidUntil,
    JsonElement ClinicalData,
    string? Observations,
    string AptitudeStatus,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt,
    PdfFileResponse? LatestPdf);

public sealed record PdfFileResponse(
    string Id,
    string CusFormId,
    string FileName,
    long SizeBytes,
    string Sha256Hash,
    int Version,
    DateTimeOffset GeneratedAt);

public sealed record EmailRequest(
    string To,
    string? Subject,
    string SendMode);

public sealed record EmailResponse(
    string Status,
    string? DeliveryEventId,
    string? SecureLink);

public sealed record WhatsappShareRequest(
    string Phone,
    string? Message);

public sealed record WhatsappShareResponse(
    string ShareUrl,
    string SecureLink,
    DateTimeOffset ExpiresAt);
