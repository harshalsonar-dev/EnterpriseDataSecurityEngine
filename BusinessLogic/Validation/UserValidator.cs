using System.Text.RegularExpressions;
using EnterpriseDataSecurityEngine.Models.ViewModels;

namespace EnterpriseDataSecurityEngine.BusinessLogic.Validation;

/// <summary>
/// Centralized validator for user registration and authentication workflows.
/// </summary>
public sealed partial class UserValidator
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    public IReadOnlyList<ValidationFailure> ValidateRegistration(RegisterViewModel model)
    {
        var errors = new List<ValidationFailure>();

        model.FullName = InputSanitizer.NormalizeSingleLine(model.FullName);
        model.Email = InputSanitizer.NormalizeEmail(model.Email);

        if (string.IsNullOrWhiteSpace(model.FullName) || model.FullName.Length < 2 || model.FullName.Length > 100)
        {
            errors.Add(new ValidationFailure(nameof(model.FullName), "Full name must be between 2 and 100 characters."));
        }

        if (string.IsNullOrWhiteSpace(model.Email) || model.Email.Length > 150 || !EmailRegex().IsMatch(model.Email))
        {
            errors.Add(new ValidationFailure(nameof(model.Email), "Provide a valid corporate email address."));
        }

        ValidatePasswordStrength(model.Password, errors);

        if (!string.Equals(model.Password, model.ConfirmPassword, StringComparison.Ordinal))
        {
            errors.Add(new ValidationFailure(nameof(model.ConfirmPassword), "Passwords do not match."));
        }

        if (model.DepartmentId <= 0)
        {
            errors.Add(new ValidationFailure(nameof(model.DepartmentId), "A valid department assignment is required."));
        }

        return errors;
    }

    public IReadOnlyList<ValidationFailure> ValidateLogin(LoginViewModel model)
    {
        var errors = new List<ValidationFailure>();
        model.Email = InputSanitizer.NormalizeEmail(model.Email);

        if (string.IsNullOrWhiteSpace(model.Email) || !EmailRegex().IsMatch(model.Email))
        {
            errors.Add(new ValidationFailure(nameof(model.Email), "Enter a valid corporate email address."));
        }

        if (string.IsNullOrEmpty(model.Password))
        {
            errors.Add(new ValidationFailure(nameof(model.Password), "Password is required."));
        }

        return errors;
    }

    private static void ValidatePasswordStrength(string? password, List<ValidationFailure> errors)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 10 || password.Length > 100)
        {
            errors.Add(new ValidationFailure("Password", "Password must be between 10 and 100 characters."));
            return;
        }

        if (password.Any(char.IsWhiteSpace))
        {
            errors.Add(new ValidationFailure("Password", "Password cannot contain whitespace characters."));
        }

        bool hasUpper = password.Any(char.IsUpper);
        bool hasLower = password.Any(char.IsLower);
        bool hasDigit = password.Any(char.IsDigit);
        bool hasSpecial = password.Any(ch => !char.IsLetterOrDigit(ch));

        if (!hasUpper || !hasLower || !hasDigit || !hasSpecial)
        {
            errors.Add(new ValidationFailure(
                "Password",
                "Password must include uppercase, lowercase, numeric, and special characters."));
        }
    }
}
