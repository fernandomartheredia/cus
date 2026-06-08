using Cus.Api.Auth;
using Cus.Api.Dtos;
using Cus.Api.Services;
using Microsoft.AspNetCore.Authorization;

namespace Cus.Api.Endpoints;

public static class CusEndpoints
{
    public static IEndpointRouteBuilder MapCusEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/cus-forms")
            .RequireAuthorization()
            .WithTags("CUS Forms");

        group.MapPost("", async (
            CusFormCreateRequest request,
            CusFormService forms,
            AuditService audit,
            HttpContext context) =>
        {
            var form = await forms.CreateAsync(request, context.User.GetUserId(), context.User.GetDoctorId());
            await audit.WriteAsync(context.User.GetUserId(), "CusForm", form.Id, "Create", context);
            return Results.Created($"/api/cus-forms/{form.Id}", form);
        });

        group.MapGet("/{id}", async (
            string id,
            CusFormService forms,
            AuditService audit,
            HttpContext context) =>
        {
            var form = await forms.GetAsync(id, context.User.GetUserId(), context.User.GetDoctorId(), context.User.GetRole());
            await audit.WriteAsync(context.User.GetUserId(), "CusForm", id, "Read", context);
            return Results.Ok(form);
        });

        group.MapPut("/{id}", async (
            string id,
            CusFormUpdateRequest request,
            CusFormService forms,
            AuditService audit,
            HttpContext context) =>
        {
            var form = await forms.UpdateAsync(id, request, context.User.GetUserId(), context.User.GetDoctorId(), context.User.GetRole());
            await audit.WriteAsync(context.User.GetUserId(), "CusForm", id, "Update", context);
            return Results.Ok(form);
        });

        group.MapPost("/{id}/complete", async (
            string id,
            CusFormService forms,
            AuditService audit,
            HttpContext context) =>
        {
            var form = await forms.CompleteAsync(id, context.User.GetUserId(), context.User.GetDoctorId(), context.User.GetRole());
            await audit.WriteAsync(context.User.GetUserId(), "CusForm", id, "Complete", context);
            return Results.Ok(form);
        });

        group.MapPost("/{id}/generate-pdf", async (
            string id,
            CusFormService forms,
            AuditService audit,
            HttpContext context) =>
        {
            var pdf = await forms.GeneratePdfAsync(id, context.User.GetUserId(), context.User.GetDoctorId(), context.User.GetRole());
            await audit.WriteAsync(context.User.GetUserId(), "CusForm", id, "GeneratePdf", context, new { pdf.Id, pdf.Version });
            return Results.Ok(pdf);
        });

        group.MapGet("/{id}/pdf", async (
            string id,
            CusFormService forms,
            AuditService audit,
            HttpContext context) =>
        {
            var (file, content) = await forms.GetPdfAsync(id, context.User.GetDoctorId(), context.User.GetRole());
            await audit.WriteAsync(context.User.GetUserId(), "CusForm", id, "DownloadPdf", context, new { file.Id });
            return Results.File(content, "application/pdf", file.FileName);
        });

        group.MapPost("/{id}/send-email", async (
            string id,
            EmailRequest request,
            CusFormService forms,
            AuditService audit,
            HttpContext context) =>
        {
            var result = await forms.SendEmailAsync(id, request, context.User.GetUserId(), context.User.GetDoctorId(), context.User.GetRole());
            await audit.WriteAsync(context.User.GetUserId(), "CusForm", id, "SendEmail", context, new { request.To, result.Status });
            return Results.Ok(result);
        });

        group.MapPost("/{id}/share-whatsapp", async (
            string id,
            WhatsappShareRequest request,
            CusFormService forms,
            AuditService audit,
            HttpContext context) =>
        {
            var result = await forms.CreateWhatsappShareAsync(id, request, context.User.GetUserId(), context.User.GetDoctorId(), context.User.GetRole());
            await audit.WriteAsync(context.User.GetUserId(), "CusForm", id, "CreateWhatsappShare", context, new { request.Phone });
            return Results.Ok(result);
        });

        app.MapGet("/api/patients/{patientId}/cus-history", [Authorize] async (
            string patientId,
            CusFormService forms,
            HttpContext context) =>
        {
            var result = await forms.GetHistoryAsync(patientId, context.User.GetUserId(), context.User.GetDoctorId(), context.User.GetRole());
            return Results.Ok(result);
        }).WithTags("CUS Forms");

        app.MapGet("/api/share/pdf/{token}", async (
            string token,
            CusFormService forms) =>
        {
            var (file, content) = await forms.GetSharedPdfAsync(token);
            return Results.File(content, "application/pdf", file.FileName);
        }).WithTags("Sharing");

        return app;
    }
}
