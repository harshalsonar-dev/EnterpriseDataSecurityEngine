using System.Text;

namespace EnterpriseDataSecurityEngine.BusinessLogic.Validation;

/// <summary>
/// Centralized input sanitizer that strips control characters and normalizes strings
/// before business-rule validation and parameterized persistence.
/// </summary>
public static class InputSanitizer
{
    public static string NormalizeText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var trimmed = input.Trim();
        var sb = new StringBuilder(trimmed.Length);
        foreach (var ch in trimmed)
        {
            // Strip null bytes and ASCII control characters except standard newline/tab if needed
            if (ch == '\0' || (char.IsControl(ch) && ch != '\n' && ch != '\r'))
            {
                continue;
            }
            sb.Append(ch);
        }

        return sb.ToString().Trim();
    }

    public static string NormalizeSingleLine(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var trimmed = input.Trim();
        var sb = new StringBuilder(trimmed.Length);
        bool prevSpace = false;

        foreach (var ch in trimmed)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!prevSpace)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
                continue;
            }

            if (ch == '\0' || char.IsControl(ch))
            {
                continue;
            }

            sb.Append(ch);
            prevSpace = false;
        }

        return sb.ToString().Trim();
    }

    public static string NormalizeEmail(string? email)
    {
        return NormalizeSingleLine(email).ToLowerInvariant();
    }

    public static string NormalizeCode(string? code)
    {
        return NormalizeSingleLine(code).ToUpperInvariant();
    }
}
