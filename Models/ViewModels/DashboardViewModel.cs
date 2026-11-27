using EnterpriseDataSecurityEngine.Models.Entities;

namespace EnterpriseDataSecurityEngine.Models.ViewModels;

public sealed class DashboardStats
{
    public int TotalRecords { get; set; }
    public int HighSensitivityRecords { get; set; }
    public int ActiveUsersCount { get; set; }
    public int TotalAuditLogsCount { get; set; }
    public int SecurityAlertsCount { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string DepartmentCode { get; set; } = string.Empty;
}

public sealed class DashboardViewModel
{
    public DashboardStats Stats { get; set; } = new();
    public IReadOnlyList<AuditLog> RecentAudits { get; set; } = Array.Empty<AuditLog>();
    public string CurrentUserName { get; set; } = string.Empty;
    public string CurrentUserRole { get; set; } = string.Empty;
    public bool IsAdmin => string.Equals(CurrentUserRole, "Admin", StringComparison.Ordinal);
}

public sealed class AuditLogListViewModel
{
    public PagedResult<AuditLog> Logs { get; set; } = new();
    public string? SearchTerm { get; set; }
    public string? Severity { get; set; }
    public string? ActionType { get; set; }
}
