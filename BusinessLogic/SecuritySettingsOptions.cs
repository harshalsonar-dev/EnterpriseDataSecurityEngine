namespace EnterpriseDataSecurityEngine.BusinessLogic;

/// <summary>
/// Strongly-typed security policy configuration bound from appsettings.json.
/// </summary>
public sealed class SecuritySettingsOptions
{
    public const string SectionName = "SecuritySettings";

    public int BcryptWorkFactor { get; set; } = 11;
    public int MaxFailedLoginAttempts { get; set; } = 5;
    public int LockoutDurationMinutes { get; set; } = 15;
    public int SessionIdleTimeoutMinutes { get; set; } = 30;
    public int CookieExpirationMinutes { get; set; } = 60;
}
