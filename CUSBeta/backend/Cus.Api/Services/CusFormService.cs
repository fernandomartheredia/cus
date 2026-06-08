using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using Cus.Api.Data;
using Cus.Api.Domain;
using Cus.Api.Dtos;
using Cus.Api.Infrastructure;
using Dapper;
using Microsoft.Extensions.Options;

namespace Cus.Api.Services;

public sealed class CusFormService
{
    private readonly DbConnectionFactory _db;
    private readonly PdfGenerator _pdfGenerator;
    private readonly FileStorageService _storage;
    private readonly EmailService _emailService;
    private readonly WhatsappShareService _whatsappShareService;
    private readonly AppOptions _appOptions;

    public CusFormService(
        DbConnectionFactory db,
        PdfGenerator pdfGenerator,
        FileStorageService storage,
        EmailService emailService,
        WhatsappShareService whatsappShareService,
        IOptions<AppOptions> appOptions)
    {
        _db = db;
        _pdfGenerator = pdfGenerator;
        _storage = storage;
        _emailService = emailService;
        _whatsappShareService = whatsappShareService;
        _appOptions = appOptions.Value;
    }

    public async Task<CusFormResponse> CreateAsync(CusFormCreateRequest request, string userId, string? doctorId)
    {
        ValidateForm(request.IssueDate, request.ValidUntil, request.ClinicalData, request.AptitudeStatus, requireClinicalFields: false);
        if (string.IsNullOrWhiteSpace(doctorId))
        {
            throw ApiException.BadRequest("The authenticated user must have an associated doctor profile.");
        }

        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var patientExists = await connection.ExecuteScalarAsync<int>(
            "select count(*) from patients where id = @PatientId and deleted_at is null;",
            new { request.PatientId },
            transaction);

        if (patientExists == 0)
        {
            throw ApiException.NotFound("Patient not found.");
        }

        var templateId = request.TemplateId;
        if (string.IsNullOrWhiteSpace(templateId))
        {
            templateId = await connection.ExecuteScalarAsync<string?>("""
                select id from cus_templates
                where is_active = 1
                order by created_at desc
                limit 1;
                """, transaction: transaction);
        }

        if (string.IsNullOrWhiteSpace(templateId))
        {
            throw ApiException.BadRequest("No active CUS template exists.");
        }

        var id = Guid.NewGuid().ToString();
        await connection.ExecuteAsync("""
            insert into cus_forms
                (id, template_id, patient_id, doctor_id, status, issue_date, valid_until, clinical_data_json, observations, aptitude_status, created_by, updated_by, created_at, updated_at)
            values
                (@Id, @TemplateId, @PatientId, @DoctorId, @Status, @IssueDate, @ValidUntil, @ClinicalDataJson, @Observations, @AptitudeStatus, @UserId, @UserId, utc_timestamp(6), utc_timestamp(6));
            """, new
        {
            Id = id,
            TemplateId = templateId,
            request.PatientId,
            DoctorId = doctorId,
            Status = CusStatuses.Draft,
            IssueDate = request.IssueDate.ToDateTime(TimeOnly.MinValue),
            ValidUntil = request.ValidUntil?.ToDateTime(TimeOnly.MinValue),
            ClinicalDataJson = JsonSerializer.Serialize(request.ClinicalData),
            request.Observations,
            request.AptitudeStatus,
            UserId = userId
        }, transaction);

        await transaction.CommitAsync();
        return await GetAsync(id, userId, doctorId, Roles.Doctor);
    }

    public async Task<CusFormResponse> GetAsync(string id, string userId, string? doctorId, string role)
    {
        await using var connection = _db.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<CusFormRow>(
            "select * from cus_forms where id = @Id and cancelled_at is null;",
            new { Id = id });

        if (row is null)
        {
            throw ApiException.NotFound("CUS form not found.");
        }

        EnsureFormAccess(row, doctorId, role);
        var latestPdf = await GetLatestPdfAsync(id);
        return ToResponse(row, latestPdf);
    }

    public async Task<IReadOnlyList<CusFormResponse>> GetHistoryAsync(string patientId, string userId, string? doctorId, string role)
    {
        await using var connection = _db.CreateConnection();
        var rows = await connection.QueryAsync<CusFormRow>("""
            select *
            from cus_forms
            where patient_id = @PatientId and cancelled_at is null
            order by created_at desc;
            """, new { PatientId = patientId });

        var responses = new List<CusFormResponse>();
        foreach (var row in rows)
        {
            EnsureFormAccess(row, doctorId, role);
            responses.Add(ToResponse(row, await GetLatestPdfAsync(row.Id)));
        }

        return responses;
    }

    public async Task<CusFormResponse> UpdateAsync(string id, CusFormUpdateRequest request, string userId, string? doctorId, string role)
    {
        ValidateForm(request.IssueDate, request.ValidUntil, request.ClinicalData, request.AptitudeStatus, requireClinicalFields: false);

        await using var connection = _db.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<CusFormRow>(
            "select * from cus_forms where id = @Id and cancelled_at is null;",
            new { Id = id });

        if (row is null)
        {
            throw ApiException.NotFound("CUS form not found.");
        }

        EnsureFormAccess(row, doctorId, role);
        if (row.Status is CusStatuses.PdfGenerated or CusStatuses.Sent)
        {
            throw ApiException.Conflict("A generated or sent CUS form cannot be edited. Create a new version instead.");
        }

        await connection.ExecuteAsync("""
            update cus_forms
            set issue_date = @IssueDate,
                valid_until = @ValidUntil,
                clinical_data_json = @ClinicalDataJson,
                observations = @Observations,
                aptitude_status = @AptitudeStatus,
                updated_by = @UserId,
                updated_at = utc_timestamp(6)
            where id = @Id;
            """, new
        {
            Id = id,
            IssueDate = request.IssueDate.ToDateTime(TimeOnly.MinValue),
            ValidUntil = request.ValidUntil?.ToDateTime(TimeOnly.MinValue),
            ClinicalDataJson = JsonSerializer.Serialize(request.ClinicalData),
            request.Observations,
            request.AptitudeStatus,
            UserId = userId
        });

        return await GetAsync(id, userId, doctorId, role);
    }

    public async Task<CusFormResponse> CompleteAsync(string id, string userId, string? doctorId, string role)
    {
        await using var connection = _db.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<CusFormRow>(
            "select * from cus_forms where id = @Id and cancelled_at is null;",
            new { Id = id });

        if (row is null)
        {
            throw ApiException.NotFound("CUS form not found.");
        }

        EnsureFormAccess(row, doctorId, role);
        var clinicalData = ParseClinicalData(row.ClinicalDataJson);
        ValidateForm(
            DateOnly.FromDateTime(row.IssueDate),
            row.ValidUntil is null ? null : DateOnly.FromDateTime(row.ValidUntil.Value),
            clinicalData,
            row.AptitudeStatus,
            requireClinicalFields: true);

        await connection.ExecuteAsync("""
            update cus_forms
            set status = @Status,
                completed_at = coalesce(completed_at, utc_timestamp(6)),
                updated_by = @UserId,
                updated_at = utc_timestamp(6)
            where id = @Id;
            """, new { Id = id, Status = CusStatuses.Completed, UserId = userId });

        return await GetAsync(id, userId, doctorId, role);
    }

    public async Task<PdfFileResponse> GeneratePdfAsync(string id, string userId, string? doctorId, string role)
    {
        var data = await GetPdfDataAsync(id);
        EnsureFormAccess(data.ToFormRow(), doctorId, role);

        if (data.Status == CusStatuses.Draft)
        {
            throw ApiException.Conflict("Complete the CUS form before generating the PDF.");
        }

        var clinicalData = ParseClinicalData(data.ClinicalDataJson);
        var model = new CusPdfModel(
            data.Id,
            DateOnly.FromDateTime(data.IssueDate),
            data.ValidUntil is null ? null : DateOnly.FromDateTime(data.ValidUntil.Value),
            data.PatientFirstName,
            data.PatientLastName,
            data.PatientDni,
            DateOnly.FromDateTime(data.PatientBirthDate),
            data.PatientSex,
            data.PatientAddress,
            data.DoctorFirstName,
            data.DoctorLastName,
            data.DoctorLicenseNumber,
            data.DoctorLicenseProvince,
            data.DoctorSpecialty,
            clinicalData,
            data.Observations,
            data.AptitudeStatus,
            "registrado en base de datos");

        var pdf = _pdfGenerator.Generate(model);
        var hash = PdfGenerator.Sha256(pdf);
        var fileName = $"CUS_{data.PatientLastName}_{data.PatientFirstName}_{DateTime.UtcNow:yyyyMMddHHmmss}.pdf"
            .Replace(' ', '_');
        var storageKey = await _storage.SavePdfAsync(fileName, pdf);

        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        var version = await connection.ExecuteScalarAsync<int>(
            "select coalesce(max(version), 0) + 1 from cus_pdf_files where cus_form_id = @Id;",
            new { Id = id },
            transaction);

        var pdfId = Guid.NewGuid().ToString();
        await connection.ExecuteAsync("""
            insert into cus_pdf_files
                (id, cus_form_id, file_name, storage_key, mime_type, size_bytes, sha256_hash, version, generated_at, generated_by)
            values
                (@Id, @CusFormId, @FileName, @StorageKey, 'application/pdf', @SizeBytes, @Sha256Hash, @Version, utc_timestamp(6), @GeneratedBy);
            """, new
        {
            Id = pdfId,
            CusFormId = id,
            FileName = fileName,
            StorageKey = storageKey,
            SizeBytes = pdf.LongLength,
            Sha256Hash = hash,
            Version = version,
            GeneratedBy = userId
        }, transaction);

        await connection.ExecuteAsync("""
            update cus_forms
            set status = case when status = 'Sent' then status else 'PdfGenerated' end,
                updated_by = @GeneratedBy,
                updated_at = utc_timestamp(6)
            where id = @CusFormId;
            """, new { CusFormId = id, GeneratedBy = userId }, transaction);

        await transaction.CommitAsync();

        return new PdfFileResponse(pdfId, id, fileName, pdf.LongLength, hash, version, DateTimeOffset.UtcNow);
    }

    public async Task<(PdfFileResponse File, byte[] Content)> GetPdfAsync(string id, string? doctorId, string role)
    {
        await using var connection = _db.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<CusFormRow>(
            "select * from cus_forms where id = @Id and cancelled_at is null;",
            new { Id = id });
        if (row is null)
        {
            throw ApiException.NotFound("CUS form not found.");
        }

        EnsureFormAccess(row, doctorId, role);
        var pdf = await GetLatestPdfAsync(id) ?? throw ApiException.NotFound("PDF has not been generated.");
        var storageKey = await connection.ExecuteScalarAsync<string?>(
            "select storage_key from cus_pdf_files where id = @Id;",
            new { pdf.Id });
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            throw ApiException.NotFound("PDF file not found.");
        }

        var content = await _storage.ReadPdfAsync(storageKey);
        return (pdf, content);
    }

    public async Task<(PdfFileResponse File, byte[] Content)> GetSharedPdfAsync(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw ApiException.NotFound("Share link not found.");
        }

        var tokenHash = PasswordHasher.HashTextToken(token);
        await using var connection = _db.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<ShareTokenRow>("""
            select st.id, st.cus_form_id, p.id as pdf_file_id, p.storage_key
            from share_tokens st
            join cus_pdf_files p on p.cus_form_id = st.cus_form_id
            where st.token_hash = @TokenHash
              and st.expires_at > utc_timestamp(6)
            order by p.version desc
            limit 1;
            """, new { TokenHash = tokenHash });

        if (row is null)
        {
            throw ApiException.NotFound("Share link expired or not found.");
        }

        await connection.ExecuteAsync(
            "update share_tokens set last_accessed_at = utc_timestamp(6) where id = @Id;",
            new { row.Id });

        var file = await GetLatestPdfAsync(row.CusFormId) ?? throw ApiException.NotFound("PDF has not been generated.");
        var content = await _storage.ReadPdfAsync(row.StorageKey);
        return (file, content);
    }

    public async Task<EmailResponse> SendEmailAsync(string id, EmailRequest request, string userId, string? doctorId, string role)
    {
        if (!IsValidEmail(request.To))
        {
            throw ApiException.BadRequest("A valid recipient email is required.");
        }

        var form = await GetAsync(id, userId, doctorId, role);
        var latestPdf = form.LatestPdf ?? throw ApiException.Conflict("Generate the PDF before sending it by email.");
        var subject = string.IsNullOrWhiteSpace(request.Subject)
            ? "Ficha CUS disponible"
            : request.Subject.Trim();

        string? secureLink = null;
        byte[]? attachment = null;
        if (string.Equals(request.SendMode, "Attachment", StringComparison.OrdinalIgnoreCase))
        {
            attachment = (await GetPdfAsync(id, doctorId, role)).Content;
        }
        else
        {
            secureLink = await CreateShareLinkAsync(id, userId, "Email");
        }

        var body = secureLink is null
            ? "<p>Se adjunta la ficha CUS generada por el profesional interviniente.</p>"
            : $"<p>La ficha CUS esta disponible en el siguiente enlace seguro por tiempo limitado:</p><p><a href=\"{secureLink}\">{secureLink}</a></p>";

        var deliveryId = Guid.NewGuid().ToString();
        try
        {
            await _emailService.SendCusEmailAsync(request.To, subject, body, attachment, latestPdf.FileName);
            await InsertDeliveryEventAsync(id, deliveryId, DeliveryChannels.Email, request.To, DeliveryStatuses.Sent, null);
            await MarkSentAsync(id, userId);
            return new EmailResponse(DeliveryStatuses.Sent, deliveryId, secureLink);
        }
        catch (Exception ex)
        {
            await InsertDeliveryEventAsync(id, deliveryId, DeliveryChannels.Email, request.To, DeliveryStatuses.Failed, ex.Message);
            throw ApiException.BadRequest("Email could not be sent. Check SMTP configuration and recipient address.");
        }
    }

    public async Task<WhatsappShareResponse> CreateWhatsappShareAsync(string id, WhatsappShareRequest request, string userId, string? doctorId, string role)
    {
        var form = await GetAsync(id, userId, doctorId, role);
        if (form.LatestPdf is null)
        {
            throw ApiException.Conflict("Generate the PDF before sharing it by WhatsApp.");
        }

        var secureLink = await CreateShareLinkAsync(id, userId, "WhatsApp");
        var defaultMessage = $"Ficha CUS disponible. Abra el enlace seguro: {secureLink}";
        var message = string.IsNullOrWhiteSpace(request.Message)
            ? defaultMessage
            : $"{request.Message.Trim()} {secureLink}";
        var shareUrl = _whatsappShareService.BuildShareUrl(request.Phone, message);

        await InsertDeliveryEventAsync(id, Guid.NewGuid().ToString(), DeliveryChannels.WhatsApp, request.Phone, DeliveryStatuses.Sent, null);
        return new WhatsappShareResponse(shareUrl, secureLink, DateTimeOffset.UtcNow.AddHours(_appOptions.ShareTokenHours));
    }

    private async Task<string> CreateShareLinkAsync(string cusFormId, string userId, string channel)
    {
        var token = PasswordHasher.NewUrlToken();
        var tokenHash = PasswordHasher.HashTextToken(token);
        var expiresAt = DateTime.UtcNow.AddHours(_appOptions.ShareTokenHours);

        await using var connection = _db.CreateConnection();
        await connection.ExecuteAsync("""
            insert into share_tokens
                (id, cus_form_id, token_hash, channel, expires_at, created_by, created_at)
            values
                (@Id, @CusFormId, @TokenHash, @Channel, @ExpiresAt, @CreatedBy, utc_timestamp(6));
            """, new
        {
            Id = Guid.NewGuid().ToString(),
            CusFormId = cusFormId,
            TokenHash = tokenHash,
            Channel = channel,
            ExpiresAt = expiresAt,
            CreatedBy = userId
        });

        return $"{_appOptions.PublicApiUrl.TrimEnd('/')}/api/share/pdf/{token}";
    }

    private async Task<CusPdfDataRow> GetPdfDataAsync(string id)
    {
        await using var connection = _db.CreateConnection();
        var data = await connection.QuerySingleOrDefaultAsync<CusPdfDataRow>("""
            select
                cf.*,
                p.first_name as patient_first_name,
                p.last_name as patient_last_name,
                p.dni as patient_dni,
                p.birth_date as patient_birth_date,
                p.sex as patient_sex,
                p.address as patient_address,
                d.first_name as doctor_first_name,
                d.last_name as doctor_last_name,
                d.license_number as doctor_license_number,
                d.license_province as doctor_license_province,
                d.specialty as doctor_specialty
            from cus_forms cf
            join patients p on p.id = cf.patient_id
            join doctors d on d.id = cf.doctor_id
            where cf.id = @Id and cf.cancelled_at is null;
            """, new { Id = id });

        return data ?? throw ApiException.NotFound("CUS form not found.");
    }

    private async Task<PdfFileResponse?> GetLatestPdfAsync(string cusFormId)
    {
        await using var connection = _db.CreateConnection();
        var row = await connection.QuerySingleOrDefaultAsync<PdfFileRow>("""
            select *
            from cus_pdf_files
            where cus_form_id = @CusFormId
            order by version desc
            limit 1;
            """, new { CusFormId = cusFormId });

        return row is null ? null : ToPdfResponse(row);
    }

    private async Task InsertDeliveryEventAsync(string cusFormId, string eventId, string channel, string recipient, string status, string? error)
    {
        await using var connection = _db.CreateConnection();
        await connection.ExecuteAsync("""
            insert into delivery_events
                (id, cus_form_id, channel, recipient, status, error_message, sent_at, created_at)
            values
                (@Id, @CusFormId, @Channel, @Recipient, @Status, @ErrorMessage, utc_timestamp(6), utc_timestamp(6));
            """, new
        {
            Id = eventId,
            CusFormId = cusFormId,
            Channel = channel,
            Recipient = recipient,
            Status = status,
            ErrorMessage = error
        });
    }

    private async Task MarkSentAsync(string id, string userId)
    {
        await using var connection = _db.CreateConnection();
        await connection.ExecuteAsync("""
            update cus_forms
            set status = 'Sent',
                updated_by = @UserId,
                updated_at = utc_timestamp(6)
            where id = @Id;
            """, new { Id = id, UserId = userId });
    }

    private static void EnsureFormAccess(CusFormRow row, string? doctorId, string role)
    {
        if (role == Roles.Doctor && row.DoctorId != doctorId)
        {
            throw ApiException.Forbidden("The CUS form belongs to another doctor.");
        }
    }

    private static void ValidateForm(
        DateOnly issueDate,
        DateOnly? validUntil,
        Dictionary<string, JsonElement>? clinicalData,
        string aptitudeStatus,
        bool requireClinicalFields)
    {
        var errors = new Dictionary<string, string[]>();
        if (issueDate == default || issueDate > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
        {
            errors["issueDate"] = ["Issue date must be valid and cannot be in the future."];
        }

        if (validUntil is not null && validUntil < issueDate)
        {
            errors["validUntil"] = ["Valid until date must be equal to or later than issue date."];
        }

        if (clinicalData is null)
        {
            errors["clinicalData"] = ["Clinical data is required."];
        }

        var allowedAptitudes = new[] { AptitudeStatuses.Pending, AptitudeStatuses.Apt, AptitudeStatuses.AptWithObservations, AptitudeStatuses.NotApt };
        if (!allowedAptitudes.Contains(aptitudeStatus))
        {
            errors["aptitudeStatus"] = ["Invalid aptitude status."];
        }

        if (requireClinicalFields && clinicalData is not null)
        {
            var required = new[] { "weightKg", "heightCm", "physicalExam", "vaccinationComplete" };
            var missing = required.Where(field => !clinicalData.ContainsKey(field)).ToArray();
            if (missing.Length > 0)
            {
                errors["clinicalData"] = [$"Missing required fields: {string.Join(", ", missing)}."];
            }

            if (aptitudeStatus == AptitudeStatuses.Pending)
            {
                errors["aptitudeStatus"] = ["Aptitude status cannot be pending when completing the form."];
            }
        }

        if (errors.Count > 0)
        {
            throw ApiException.BadRequest("Validation failed.", errors);
        }
    }

    private static Dictionary<string, JsonElement> ParseClinicalData(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json) ?? [];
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

    private static CusFormResponse ToResponse(CusFormRow row, PdfFileResponse? pdf)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(row.ClinicalDataJson) ? "{}" : row.ClinicalDataJson);
        return new CusFormResponse(
            row.Id,
            row.TemplateId,
            row.PatientId,
            row.DoctorId,
            row.Status,
            DateOnly.FromDateTime(row.IssueDate),
            row.ValidUntil is null ? null : DateOnly.FromDateTime(row.ValidUntil.Value),
            document.RootElement.Clone(),
            row.Observations,
            row.AptitudeStatus,
            new DateTimeOffset(DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc)),
            new DateTimeOffset(DateTime.SpecifyKind(row.UpdatedAt, DateTimeKind.Utc)),
            row.CompletedAt is null ? null : new DateTimeOffset(DateTime.SpecifyKind(row.CompletedAt.Value, DateTimeKind.Utc)),
            pdf);
    }

    private static PdfFileResponse ToPdfResponse(PdfFileRow row)
        => new(
            row.Id,
            row.CusFormId,
            row.FileName,
            row.SizeBytes,
            row.Sha256Hash,
            row.Version,
            new DateTimeOffset(DateTime.SpecifyKind(row.GeneratedAt, DateTimeKind.Utc)));

    private class CusFormRow
    {
        public string Id { get; init; } = "";
        public string TemplateId { get; init; } = "";
        public string PatientId { get; init; } = "";
        public string DoctorId { get; init; } = "";
        public string Status { get; init; } = "";
        public DateTime IssueDate { get; init; }
        public DateTime? ValidUntil { get; init; }
        public string ClinicalDataJson { get; init; } = "{}";
        public string? Observations { get; init; }
        public string AptitudeStatus { get; init; } = "";
        public DateTime CreatedAt { get; init; }
        public DateTime UpdatedAt { get; init; }
        public DateTime? CompletedAt { get; init; }
    }

    private sealed class PdfFileRow
    {
        public string Id { get; init; } = "";
        public string CusFormId { get; init; } = "";
        public string FileName { get; init; } = "";
        public string StorageKey { get; init; } = "";
        public long SizeBytes { get; init; }
        public string Sha256Hash { get; init; } = "";
        public int Version { get; init; }
        public DateTime GeneratedAt { get; init; }
    }

    private sealed class ShareTokenRow
    {
        public string Id { get; init; } = "";
        public string CusFormId { get; init; } = "";
        public string PdfFileId { get; init; } = "";
        public string StorageKey { get; init; } = "";
    }

    private sealed class CusPdfDataRow : CusFormRow
    {
        public string PatientFirstName { get; init; } = "";
        public string PatientLastName { get; init; } = "";
        public string? PatientDni { get; init; }
        public DateTime PatientBirthDate { get; init; }
        public string PatientSex { get; init; } = "";
        public string? PatientAddress { get; init; }
        public string DoctorFirstName { get; init; } = "";
        public string DoctorLastName { get; init; } = "";
        public string DoctorLicenseNumber { get; init; } = "";
        public string DoctorLicenseProvince { get; init; } = "";
        public string? DoctorSpecialty { get; init; }

        public CusFormRow ToFormRow()
            => new()
            {
                Id = Id,
                TemplateId = TemplateId,
                PatientId = PatientId,
                DoctorId = DoctorId,
                Status = Status,
                IssueDate = IssueDate,
                ValidUntil = ValidUntil,
                ClinicalDataJson = ClinicalDataJson,
                Observations = Observations,
                AptitudeStatus = AptitudeStatus,
                CreatedAt = CreatedAt,
                UpdatedAt = UpdatedAt,
                CompletedAt = CompletedAt
            };
    }
}
