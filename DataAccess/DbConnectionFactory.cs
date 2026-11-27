using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace EnterpriseDataSecurityEngine.DataAccess;

/// <summary>
/// Centralized factory managing SqlConnection lifecycles, command creation,
/// ACID transaction scopes, and transient SQL error retries.
/// </summary>
public interface IDbConnectionFactory
{
    Task<SqlConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default);
    SqlCommand CreateStoredProcedureCommand(SqlConnection connection, string storedProcedureName, SqlTransaction? transaction = null);
    Task<T> ExecuteWithRetryAsync<T>(Func<SqlConnection, Task<T>> operation, CancellationToken cancellationToken = default);
    Task ExecuteWithRetryAsync(Func<SqlConnection, Task> operation, CancellationToken cancellationToken = default);
    Task<T> ExecuteInTransactionAsync<T>(
        Func<SqlConnection, SqlTransaction, Task<T>> operation,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default);
}

public sealed class DbConnectionFactory : IDbConnectionFactory
{
    private static readonly HashSet<int> TransientSqlErrorNumbers = new()
    {
        -2,     // Timeout expired
        53,     // Network path not found / server not reachable
        64,     // Error on server connection
        233,    // No process is on the other end of the pipe
        1205,   // Deadlock victim
        10053,  // Transport-level error (software caused connection abort)
        10054,  // Connection forcibly closed by remote host
        10060,  // Network or instance-specific timeout
        10928,  // Resource ID limit reached
        10929,  // Resource ID minimum guarantee
        40197,  // Service error processing request
        40501,  // Service busy
        40613,  // Database unavailable
        49918,  // Not enough resources
        49919,  // Too many create/update operations
        49920   // Too many operations in progress
    };

    private readonly string _connectionString;
    private readonly DatabaseResilienceOptions _options;
    private readonly ILogger<DbConnectionFactory> _logger;

    public DbConnectionFactory(
        IConfiguration configuration,
        IOptions<DatabaseResilienceOptions> options,
        ILogger<DbConnectionFactory> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
        _options = options.Value;
        _logger = logger;
    }

    public async Task<SqlConnection> CreateOpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public SqlCommand CreateStoredProcedureCommand(
        SqlConnection connection,
        string storedProcedureName,
        SqlTransaction? transaction = null)
    {
        var command = connection.CreateCommand();
        command.CommandType = CommandType.StoredProcedure;
        command.CommandText = storedProcedureName;
        command.CommandTimeout = Math.Max(5, _options.CommandTimeoutSeconds);
        if (transaction is not null)
        {
            command.Transaction = transaction;
        }
        return command;
    }

    public async Task<T> ExecuteWithRetryAsync<T>(
        Func<SqlConnection, Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        var maxRetries = Math.Max(0, _options.MaxRetryCount);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var connection = await CreateOpenConnectionAsync(cancellationToken);
                return await operation(connection);
            }
            catch (Exception ex) when (attempt < maxRetries && IsTransient(ex))
            {
                var delay = ComputeBackoffDelay(attempt);
                _logger.LogWarning(
                    ex,
                    "Transient SQL failure on attempt {Attempt}/{MaxAttempts}. Retrying in {DelayMs}ms.",
                    attempt + 1,
                    maxRetries + 1,
                    (int)delay.TotalMilliseconds);
                await Task.Delay(delay, cancellationToken);
            }
        }
    }

    public Task ExecuteWithRetryAsync(
        Func<SqlConnection, Task> operation,
        CancellationToken cancellationToken = default)
    {
        return ExecuteWithRetryAsync(async connection =>
        {
            await operation(connection);
            return true;
        }, cancellationToken);
    }

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<SqlConnection, SqlTransaction, Task<T>> operation,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default)
    {
        var maxRetries = Math.Max(0, _options.MaxRetryCount);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var connection = await CreateOpenConnectionAsync(cancellationToken);
                await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(isolationLevel, cancellationToken);

                try
                {
                    var result = await operation(connection, transaction);
                    await transaction.CommitAsync(cancellationToken);
                    return result;
                }
                catch
                {
                    await SafeRollbackAsync(transaction);
                    throw;
                }
            }
            catch (Exception ex) when (attempt < maxRetries && IsTransient(ex))
            {
                var delay = ComputeBackoffDelay(attempt);
                _logger.LogWarning(
                    ex,
                    "Transient SQL transaction failure on attempt {Attempt}/{MaxAttempts}. Retrying transaction in {DelayMs}ms.",
                    attempt + 1,
                    maxRetries + 1,
                    (int)delay.TotalMilliseconds);
                await Task.Delay(delay, cancellationToken);
            }
        }
    }

    private async Task SafeRollbackAsync(SqlTransaction transaction)
    {
        try
        {
            if (transaction.Connection is not null)
            {
                await transaction.RollbackAsync();
            }
        }
        catch (Exception rollbackEx)
        {
            _logger.LogError(rollbackEx, "Failed to roll back SQL transaction after an error.");
        }
    }

    private static bool IsTransient(Exception ex)
    {
        if (ex is TimeoutException)
        {
            return true;
        }

        if (ex is SqlException sqlEx)
        {
            foreach (SqlError error in sqlEx.Errors)
            {
                if (TransientSqlErrorNumbers.Contains(error.Number))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private TimeSpan ComputeBackoffDelay(int attempt)
    {
        var baseMs = Math.Max(50, _options.RetryBaseDelayMs);
        var exponentialMs = baseMs * Math.Pow(2, attempt);
        var jitterMs = Random.Shared.Next(0, 75);
        return TimeSpan.FromMilliseconds(exponentialMs + jitterMs);
    }
}
