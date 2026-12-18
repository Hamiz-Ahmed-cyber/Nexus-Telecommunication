using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Nexus.Models;

/// <summary>One named value, for example MaintenanceMode = true.</summary>
[Table("SiteSettings")]
public class SiteSetting
{
    [Key, MaxLength(50)] public string SettingKey { get; set; } = "";
    [MaxLength(500)] public string SettingValue { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A page the admin edits and visitors read at /info/{slug}.</summary>
[Table("SitePages")]
public class SitePage
{
    [Key] public int SitePageId { get; set; }
    [MaxLength(60)] public string Slug { get; set; } = "";
    [MaxLength(120)] public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public bool IsPublished { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int? UpdatedByUserId { get; set; }
}

/// <summary>One unhandled exception, saved by ErrorLoggingMiddleware.</summary>
[Table("ErrorLogs")]
public class ErrorLog
{
    [Key] public int ErrorLogId { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    [MaxLength(300)] public string Path { get; set; } = "";
    [MaxLength(10)] public string HttpMethod { get; set; } = "";
    [MaxLength(200)] public string ExceptionType { get; set; } = "";
    [MaxLength(1000)] public string Message { get; set; } = "";
    public string? StackTrace { get; set; }
    [MaxLength(50)] public string Username { get; set; } = "anonymous";
    [MaxLength(45)] public string? IpAddress { get; set; }
    public bool IsResolved { get; set; }
}
