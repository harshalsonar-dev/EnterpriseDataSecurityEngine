using System.Text.RegularExpressions;
using EnterpriseDataSecurityEngine.Models.ViewModels;

namespace EnterpriseDataSecurityEngine.BusinessLogic.Validation;

/// <summary>
/// Centralized validation engine for SensitiveRecord inputs and classification rules.
/// </summary>
public sealed partial class RecordValidator
{
    public static readonly IReadOnlySet<string> AllowedClassifications = new HashSet<string>(StringComparer.Ordinal)
    {
        "Public",
        "Internal",
        "Confidential",
        "Restricted"
    };

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9\-]{2,31}$", RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex RecordCodeRegex();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^[+0-9()\-\s]{7,30}$", RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"^[A-Za-z0-9\-_/\.]{3,64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex ReferenceRegex();

    public IReadOnlyList<ValidationFailure> Validate(RecordViewModel model, bool isAdmin)
    {
        var errors = new List<ValidationFailure>();

        model.RecordCode = InputSanitizer.NormalizeCode(model.RecordCode);
        model.FullName = InputSanitizer.NormalizeSingleLine(model.FullName);
        model.ClassificationLevel = InputSanitizer.NormalizeSingleLine(model.ClassificationLevel);
        model.ContactEmail = InputSanitizer.NormalizeEmail(model.ContactEmail);
        model.ContactPhone = InputSanitizer.NormalizeSingleLine(model.ContactPhone);
        model.NationalIdOrRef = InputSanitizer.NormalizeSingleLine(model.NationalIdOrRef);
        model.Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : InputSanitizer.NormalizeText(model.Notes);

        if (!RecordCodeRegex().IsMatch(model.RecordCode))
        {
            errors.Add(new ValidationFailure(
                nameof(model.RecordCode),
                "Record Code must be 3-32 uppercase alphanumeric characters or hyphens (e.g., REC-FIN-1004)."));
        }

        if (string.IsNullOrWhiteSpace(model.FullName) || model.FullName.Length < 2 || model.FullName.Length > 120)
        {
            errors.Add(new ValidationFailure(
                nameof(model.FullName),
                "Subject full name must be between 2 and 120 characters."));
        }

        if (!AllowedClassifications.Contains(model.ClassificationLevel))
        {
            errors.Add(new ValidationFailure(
                nameof(model.ClassificationLevel),
                "Classification must be Public, Internal, Confidential, or Restricted."));
        }

        if (string.IsNullOrWhiteSpace(model.ContactEmail) || model.ContactEmail.Length > 150 || !EmailRegex().IsMatch(model.ContactEmail))
        {
            errors.Add(new ValidationFailure(
                nameof(model.ContactEmail),
                "Provide a valid contact email address."));
        }

        if (!PhoneRegex().IsMatch(model.ContactPhone))
        {
            errors.Add(new ValidationFailure(
                nameof(model.ContactPhone),
                "Contact phone must be 7-30 characters containing digits, spaces, '+', '-', or parentheses."));
        }

        if (!ReferenceRegex().IsMatch(model.NationalIdOrRef))
        {
            errors.Add(new ValidationFailure(
                nameof(model.NationalIdOrRef),
                "Reference/National ID must be 3-64 alphanumeric characters (allowing '-', '_', '/', '.')."));
        }

        if (model.Notes is not null && model.Notes.Length > 1000)
        {
            errors.Add(new ValidationFailure(
                nameof(model.Notes),
                "Security notes cannot exceed 1000 characters."));
        }

        if (isAdmin && model.DepartmentId <= 0)
        {
            errors.Add(new ValidationFailure(
                nameof(model.DepartmentId),
                "Please select a valid target department."));
        }

        return errors;
    }
}
