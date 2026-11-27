namespace EnterpriseDataSecurityEngine.Models.Entities;

/// <summary>
/// Represents a confidential business or personnel record isolated by DepartmentId.
/// </summary>
public sealed class SensitiveRecord
{
    public int RecordId { get; set; }
    public string RecordCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string ClassificationLevel { get; set; } = "Internal";
    public string ContactEmail { get; set; } = string.Empty;
    public string ContactPhone { get; set; } = string.Empty;
    public string NationalIdOrRef { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public int DepartmentId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public int? UpdatedByUserId { get; set; }
    public string? UpdatedByName { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Non-PII ownership metadata returned for cross-department tamper detection.
/// </summary>
public sealed class RecordOwnershipInfo
{
    public int RecordId { get; set; }
    public string RecordCode { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
    public bool IsDeleted { get; set; }
}
