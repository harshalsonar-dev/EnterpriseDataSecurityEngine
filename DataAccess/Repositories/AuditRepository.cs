using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using Microsoft.Data.SqlClient;

namespace EnterpriseDataSecurityEngine.DataAccess.Repositories;

public sealed class AuditRepository : IAuditRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public AuditRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public Task<long> InsertAsync(AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(
            connection => ExecuteInsertCommandAsync(_connectionFactory, connection, null, auditLog, cancellationToken),
            cancellationToken);
    }

    internal static Task<long> InsertWithinTransactionAsync(
        IDbConnectionFactory connectionFactory,
        SqlConnection connection,
        SqlTransaction transaction,
        AuditLog auditLog,
        CancellationToken cancellationToken = default)
    {
        return ExecuteInsertCommandAsync(connectionFactory, connection, transaction, auditLog, cancellationToken);
    }

    public Task<PagedResult<AuditLog>> GetPagedAsync(
        string? searchTerm,
        string? severity,
        string? actionType,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPageNumber = pageNumber < 1 ? 1 : pageNumber;
        var normalizedPageSize = (pageSize < 1 || pageSize > 100) ? 15 : pageSize;

        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_AuditLogs_GetPaged");

            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@SearchTerm", searchTerm, 150));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Severity", severity, 20));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@ActionType", actionType, 50));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@PageNumber", normalizedPageNumber));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@PageSize", normalizedPageSize));

            var totalCountParam = SqlParameterHelper.CreateIntOutput("@TotalCount");
            command.Parameters.Add(totalCountParam);

            var items = new List<AuditLog>();
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    items.Add(MapAuditLog(reader));
                }
            }

            var totalCount = totalCountParam.Value == DBNull.Value ? 0 : (int)totalCountParam.Value;
            return new PagedResult<AuditLog>
            {
                Items = items,
                PageNumber = normalizedPageNumber,
                PageSize = normalizedPageSize,
                TotalCount = totalCount
            };
        }, cancellationToken);
    }

    public Task<IReadOnlyList<AuditLog>> GetRecentAsync(
        string userRole,
        int userDepartmentId,
        int topN = 8,
        CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_AuditLogs_GetRecent");

            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@UserRole", userRole, 30));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UserDepartmentId", userDepartmentId));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@TopN", topN));

            var items = new List<AuditLog>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(MapAuditLog(reader));
            }

            return (IReadOnlyList<AuditLog>)items;
        }, cancellationToken);
    }

    private static async Task<long> ExecuteInsertCommandAsync(
        IDbConnectionFactory connectionFactory,
        SqlConnection connection,
        SqlTransaction? transaction,
        AuditLog auditLog,
        CancellationToken cancellationToken)
    {
        using var command = connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_AuditLogs_Insert", transaction);

        command.Parameters.Add(SqlParameterHelper.CreateInt("@UserId", auditLog.UserId));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@UserEmail", auditLog.UserEmail, 150));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@UserRole", auditLog.UserRole, 30));
        command.Parameters.Add(SqlParameterHelper.CreateInt("@DepartmentId", auditLog.DepartmentId));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@ActionType", auditLog.ActionType, 50));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@EntityName", auditLog.EntityName, 50));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@EntityId", auditLog.EntityId, 64));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Severity", auditLog.Severity, 20));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@IpAddress", auditLog.IpAddress, 64));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Details", auditLog.Details, 1000));

        var newIdParam = SqlParameterHelper.CreateBigIntOutput("@NewAuditLogId");
        command.Parameters.Add(newIdParam);

        await command.ExecuteNonQueryAsync(cancellationToken);
        return newIdParam.Value == DBNull.Value ? 0L : (long)newIdParam.Value;
    }

    private static AuditLog MapAuditLog(SqlDataReader reader)
    {
        return new AuditLog
        {
            AuditLogId = reader.GetInt64("AuditLogId"),
            UserId = reader.GetNullableInt32("UserId"),
            UserEmail = reader.GetNullableString("UserEmail"),
            UserRole = reader.GetNullableString("UserRole"),
            DepartmentId = reader.GetNullableInt32("DepartmentId"),
            DepartmentName = reader.GetNullableString("DepartmentName"),
            ActionType = reader.GetString("ActionType"),
            EntityName = reader.GetString("EntityName"),
            EntityId = reader.GetNullableString("EntityId"),
            Severity = reader.GetString("Severity"),
            IpAddress = reader.GetNullableString("IpAddress"),
            Details = reader.GetString("Details"),
            CreatedAt = reader.GetDateTime("CreatedAt")
        };
    }
}
