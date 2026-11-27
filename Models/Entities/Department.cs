namespace EnterpriseDataSecurityEngine.Models.Entities;

/// <summary>
/// Represents an organizational boundary used for row-level data isolation.
/// </summary>
public sealed class Department
{
    public int DepartmentId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}
