using System.Security.Claims;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// Writes the audit trail. Record() only ADDS the row; the caller's SaveChangesAsync stores it
/// in the same save as the change itself, so a change and its log can never get out of step.
/// </summary>
public class AuditService
{
    private readonly NexusDbContext _db;
    private readonly IHttpContextAccessor _http;

    public AuditService(NexusDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    public void Record(string action, string entityType, string? entityId, string? details = null)
    {
        var ctx = _http.HttpContext;
        int? userId = null;
        if (int.TryParse(ctx?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) userId = id;

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Username = ctx?.User.Identity?.Name ?? "system",
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details is { Length: > 500 } ? details[..500] : details,
            IpAddress = ctx?.Connection.RemoteIpAddress?.ToString(),
            CreatedAt = DateTime.UtcNow
        });
    }
}
