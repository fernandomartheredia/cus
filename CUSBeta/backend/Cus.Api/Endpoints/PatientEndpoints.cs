using Cus.Api.Auth;
using Cus.Api.Dtos;
using Cus.Api.Services;
using Microsoft.AspNetCore.Authorization;

namespace Cus.Api.Endpoints;

public static class PatientEndpoints
{
    public static IEndpointRouteBuilder MapPatientEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/patients")
            .RequireAuthorization()
            .WithTags("Patients");

        group.MapGet("", async (string? query, PatientService patients) =>
        {
            var result = await patients.SearchAsync(query);
            return Results.Ok(result);
        });

        group.MapPost("", async (
            PatientRequest request,
            PatientService patients,
            AuditService audit,
            HttpContext context) =>
        {
            var patient = await patients.CreateAsync(request);
            await audit.WriteAsync(context.User.GetUserId(), "Patient", patient.Id, "Create", context);
            return Results.Created($"/api/patients/{patient.Id}", patient);
        });

        group.MapGet("/{id}", async (
            string id,
            PatientService patients,
            AuditService audit,
            HttpContext context) =>
        {
            var patient = await patients.GetAsync(id);
            await audit.WriteAsync(context.User.GetUserId(), "Patient", id, "Read", context);
            return Results.Ok(patient);
        });

        group.MapPut("/{id}", async (
            string id,
            PatientRequest request,
            PatientService patients,
            AuditService audit,
            HttpContext context) =>
        {
            var patient = await patients.UpdateAsync(id, request);
            await audit.WriteAsync(context.User.GetUserId(), "Patient", id, "Update", context);
            return Results.Ok(patient);
        });

        return app;
    }
}
