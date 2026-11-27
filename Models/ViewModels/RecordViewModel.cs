using System.ComponentModel.DataAnnotations;
using EnterpriseDataSecurityEngine.Models.Entities;

namespace EnterpriseDataSecurityEngine.Models.ViewModels;

public sealed class RecordViewModel
{
    public int RecordId { get; set; }

    [Required(ErrorMessage = "Record code is required.")]
    [StringLength(32, MinimumLength = 3)]
    [Display(Name = "Record Code")]
    public string RecordCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Subject full name is required.")]
    [StringLength(120, MinimumLength = 2)]
    [Display(Name = "Subject Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Classification level is required.")]
    [Display(Name = "Classification Level")]
    public string ClassificationLevel { get; set; } = "Confidential";

    [Required(ErrorMessage = "Contact email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid contact email.")]
    [StringLength(150)]
    [Display(Name = "Contact Email")]
    public string ContactEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Contact phone is required.")]
    [StringLength(30, MinimumLength = 7)]
    [Display(Name = "Contact Phone")]
    public string ContactPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Reference or National ID is required.")]
    [StringLength(64, MinimumLength = 3)]
    [Display(Name = "National ID / Reference")]
    public string NationalIdOrRef { get; set; } = string.Empty;

    [StringLength(1000)]
    [Display(Name = "Security Notes")]
    public string? Notes { get; set; }

    [Display(Name = "Department")]
    public int DepartmentId { get; set; }

    public string DepartmentName { get; set; } = string.Empty;
    public string DepartmentCode { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public string? UpdatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public IReadOnlyList<Department> AvailableDepartments { get; set; } = Array.Empty<Department>();
}

public sealed class RecordListViewModel
{
    public PagedResult<SensitiveRecord> Records { get; set; } = new();
    public string? SearchTerm { get; set; }
    public string? ClassificationLevel { get; set; }
    public int? FilterDepartmentId { get; set; }
    public bool IsAdmin { get; set; }
    public int CurrentUserDepartmentId { get; set; }
    public string CurrentUserDepartmentName { get; set; } = string.Empty;
    public IReadOnlyList<Department> Departments { get; set; } = Array.Empty<Department>();
}
