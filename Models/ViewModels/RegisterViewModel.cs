using System.ComponentModel.DataAnnotations;
using EnterpriseDataSecurityEngine.Models.Entities;

namespace EnterpriseDataSecurityEngine.Models.ViewModels;

public sealed class RegisterViewModel
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Full name must be between 2 and 100 characters.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Corporate email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150)]
    [Display(Name = "Corporate Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 10, ErrorMessage = "Password must be at least 10 characters.")]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Department assignment is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Select a valid department.")]
    [Display(Name = "Assigned Department")]
    public int DepartmentId { get; set; }

    public IReadOnlyList<Department> AvailableDepartments { get; set; } = Array.Empty<Department>();
}
