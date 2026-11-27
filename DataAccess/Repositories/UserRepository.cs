using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.Models.Entities;
using Microsoft.Data.SqlClient;

namespace EnterpriseDataSecurityEngine.DataAccess.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public UserRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Users_GetByEmail");
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Email", email, 150));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken) ? MapUser(reader) : null;
        }, cancellationToken);
    }

    public Task<User?> GetByIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Users_GetById");
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UserId", userId));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken) ? MapUser(reader) : null;
        }, cancellationToken);
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Users_EmailExists");
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Email", email, 150));

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is bool exists && exists;
        }, cancellationToken);
    }

    public Task<int> CreateWithAuditAsync(User user, AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteInTransactionAsync(async (connection, transaction) =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Users_Create", transaction);

            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@FullName", user.FullName, 100));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Email", user.Email, 150));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@PasswordHash", user.PasswordHash, 255));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Role", user.Role, 30));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@DepartmentId", user.DepartmentId));

            var newUserIdParam = SqlParameterHelper.CreateIntOutput("@NewUserId");
            command.Parameters.Add(newUserIdParam);

            await command.ExecuteNonQueryAsync(cancellationToken);
            var newUserId = (int)newUserIdParam.Value;

            auditLog.UserId = newUserId;
            auditLog.EntityId = newUserId.ToString();

            await AuditRepository.InsertWithinTransactionAsync(
                _connectionFactory,
                connection,
                transaction,
                auditLog,
                cancellationToken);

            return newUserId;
        }, cancellationToken: cancellationToken);
    }

    public Task UpdateLoginSuccessAsync(int userId, CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Users_UpdateLoginSuccess");
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UserId", userId));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }, cancellationToken);
    }

    public Task<FailedLoginResult?> RecordFailedLoginAsync(
        string email,
        int maxFailedAttempts,
        int lockoutMinutes,
        CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Users_RecordFailedLogin");
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Email", email, 150));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@MaxFailedAttempts", maxFailedAttempts));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@LockoutMinutes", lockoutMinutes));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new FailedLoginResult
            {
                UserId = reader.GetInt32("UserId"),
                Email = reader.GetString("Email"),
                Role = reader.GetString("Role"),
                DepartmentId = reader.GetInt32("DepartmentId"),
                FailedLoginAttempts = reader.GetInt32("FailedLoginAttempts"),
                LockoutEndUtc = reader.GetNullableDateTime("LockoutEndUtc"),
                IsLockedNow = reader.GetBoolean("IsLockedNow")
            };
        }, cancellationToken);
    }

    private static User MapUser(SqlDataReader reader)
    {
        return new User
        {
            UserId = reader.GetInt32("UserId"),
            FullName = reader.GetString("FullName"),
            Email = reader.GetString("Email"),
            PasswordHash = reader.GetString("PasswordHash"),
            Role = reader.GetString("Role"),
            DepartmentId = reader.GetInt32("DepartmentId"),
            DepartmentCode = reader.GetString("DepartmentCode"),
            DepartmentName = reader.GetString("DepartmentName"),
            IsActive = reader.GetBoolean("IsActive"),
            FailedLoginAttempts = reader.GetInt32("FailedLoginAttempts"),
            LockoutEndUtc = reader.GetNullableDateTime("LockoutEndUtc"),
            LastLoginAt = reader.GetNullableDateTime("LastLoginAt"),
            CreatedAt = reader.GetDateTime("CreatedAt"),
            UpdatedAt = reader.GetDateTime("UpdatedAt")
        };
    }
}
