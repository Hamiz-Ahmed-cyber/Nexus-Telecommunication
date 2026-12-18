using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Nexus.Models;

/// <summary>One row per admin action: who, what, on which record, when.</summary>
[Table("AuditLogs")]
public class AuditLog
{
    [Key]
    public int AuditLogId { get; set; }
    public int? UserId { get; set; }
    [MaxLength(50)] public string Username { get; set; } = "";
    [MaxLength(60)] public string Action { get; set; } = "";
    [MaxLength(30)] public string EntityType { get; set; } = "";
    [MaxLength(30)] public string? EntityId { get; set; }
    [MaxLength(500)] public string? Details { get; set; }
    [MaxLength(45)] public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
