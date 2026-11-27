namespace EnterpriseDataSecurityEngine.Models.Entities;

/// <summary>
/// Immutable security and data mutation audit trail entry.
/// </summary>
public sealed class AuditLog
{
    public long AuditLogId { get; set; }
    public int? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string? UserRole { get; set; }
    public int? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string Severity { get; set; } = "Info";
    public string? IpAddress { get; set; }
    public string Details { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
