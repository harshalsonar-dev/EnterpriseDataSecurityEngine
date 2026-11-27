namespace EnterpriseDataSecurityEngine.BusinessLogic.Validation;

/// <summary>
/// Server-side masking utilities for confidential contact and reference fields.
/// </summary>
public static class DataMaskingHelper
{
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "—";
        }

        var atIndex = email.IndexOf('@');
        if (atIndex <= 1)
        {
            return "***" + (atIndex >= 0 ? email[atIndex..] : string.Empty);
        }

        var local = email[..atIndex];
        var domain = email[atIndex..];
        return $"{local[0]}***{local[^1]}{domain}";
    }

    public static string MaskPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return "—";
        }

        var trimmed = phone.Trim();
        if (trimmed.Length <= 4)
        {
            return new string('*', trimmed.Length);
        }

        var visibleTail = trimmed[^4..];
        var prefix = trimmed.StartsWith('+') ? "+" : string.Empty;
        return $"{prefix}***-***-{visibleTail}";
    }

    public static string MaskReference(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return "—";
        }

        var trimmed = reference.Trim();
        if (trimmed.Length <= 4)
        {
            return new string('*', trimmed.Length);
        }

        if (trimmed.Length <= 8)
        {
            return $"{new string('•', trimmed.Length - 2)}{trimmed[^2..]}";
        }

        return $"{trimmed[..2]}••••{trimmed[^4..]}";
    }
}
