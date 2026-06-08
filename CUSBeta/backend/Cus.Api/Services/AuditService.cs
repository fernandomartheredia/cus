using System.Text.Json;
using Cus.Api.Data;
using Dapper;

namespace Cus.Api.Services;

public sealed class AuditService
{
    private readonly DbConnectionFactory _db;

    public AuditService(DbConnectionFactory db)
    {
        _db = db;
    }

    public async Task WriteAsync(
        string? userId,
        string entityType,
        string entityId,
        string action,
        HttpContext httpContext,
        object? metadata = null)
    {
        await using var connection = _db.CreateConnection();
        var sql = """
            insert into audit_logs
                (id, user_id, entity_type, entity_id, action, ip_address, user_agent, metadata_json, created_at)
            values
                (@Id, @UserId, @EntityType, @EntityId, @Action, @IpAddress, @UserAgent, @MetadataJson, utc_timestamp(6));
            """;

        await connection.ExecuteAsync(sql, new
        {
            Id = Guid.NewGuid().ToString(),
            UserId = userId,
            EntityType = entityType,
            EntityId = entityId,
            Action = action,
            IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = httpContext.Request.Headers.UserAgent.ToString(),
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata)
        });
    }
}
