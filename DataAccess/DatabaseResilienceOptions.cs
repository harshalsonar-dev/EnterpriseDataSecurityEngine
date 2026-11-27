namespace EnterpriseDataSecurityEngine.DataAccess;

/// <summary>
/// Configuration options controlling SQL Server command timeouts and transient retry behavior.
/// </summary>
public sealed class DatabaseResilienceOptions
{
    public const string SectionName = "DatabaseResilience";

    public int MaxRetryCount { get; set; } = 3;
    public int RetryBaseDelayMs { get; set; } = 200;
    public int CommandTimeoutSeconds { get; set; } = 30;
}
