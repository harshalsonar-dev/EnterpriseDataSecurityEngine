using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using Microsoft.Data.SqlClient;

namespace EnterpriseDataSecurityEngine.DataAccess.Repositories;

public sealed class RecordRepository : IRecordRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public RecordRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public Task<PagedResult<SensitiveRecord>> GetPagedAsync(
        string userRole,
        int userDepartmentId,
        string? searchTerm,
        string? classificationLevel,
        int? filterDepartmentId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPageNumber = pageNumber < 1 ? 1 : pageNumber;
        var normalizedPageSize = (pageSize < 1 || pageSize > 100) ? 10 : pageSize;

        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Records_GetPaged");

            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@UserRole", userRole, 30));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UserDepartmentId", userDepartmentId));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@SearchTerm", searchTerm, 120));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@ClassificationLevel", classificationLevel, 30));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@FilterDepartmentId", filterDepartmentId));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@PageNumber", normalizedPageNumber));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@PageSize", normalizedPageSize));

            var totalCountParam = SqlParameterHelper.CreateIntOutput("@TotalCount");
            command.Parameters.Add(totalCountParam);

            var items = new List<SensitiveRecord>();
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    items.Add(MapSensitiveRecord(reader));
                }
            }

            var totalCount = totalCountParam.Value == DBNull.Value ? 0 : (int)totalCountParam.Value;
            return new PagedResult<SensitiveRecord>
            {
                Items = items,
                PageNumber = normalizedPageNumber,
                PageSize = normalizedPageSize,
                TotalCount = totalCount
            };
        }, cancellationToken);
    }

    public Task<SensitiveRecord?> GetByIdAsync(
        int recordId,
        string userRole,
        int userDepartmentId,
        CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Records_GetById");

            command.Parameters.Add(SqlParameterHelper.CreateInt("@RecordId", recordId));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@UserRole", userRole, 30));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UserDepartmentId", userDepartmentId));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken) ? MapSensitiveRecord(reader) : null;
        }, cancellationToken);
    }

    public Task<RecordOwnershipInfo?> GetOwnershipInfoAsync(int recordId, CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Records_GetOwnershipInfo");
            command.Parameters.Add(SqlParameterHelper.CreateInt("@RecordId", recordId));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new RecordOwnershipInfo
            {
                RecordId = reader.GetInt32("RecordId"),
                RecordCode = reader.GetString("RecordCode"),
                DepartmentId = reader.GetInt32("DepartmentId"),
                IsDeleted = reader.GetBoolean("IsDeleted")
            };
        }, cancellationToken);
    }

    public Task<bool> RecordCodeExistsAsync(
        string recordCode,
        int? excludeRecordId = null,
        CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Records_RecordCodeExists");
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@RecordCode", recordCode, 32));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@ExcludeRecordId", excludeRecordId));

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is bool exists && exists;
        }, cancellationToken);
    }

    public Task<int> CreateWithAuditAsync(
        SensitiveRecord record,
        AuditLog auditLog,
        CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteInTransactionAsync(async (connection, transaction) =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Records_Create", transaction);

            AddRecordPayloadParameters(command, record);
            command.Parameters.Add(SqlParameterHelper.CreateInt("@DepartmentId", record.DepartmentId));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@CreatedByUserId", record.CreatedByUserId));

            var newRecordIdParam = SqlParameterHelper.CreateIntOutput("@NewRecordId");
            command.Parameters.Add(newRecordIdParam);

            await command.ExecuteNonQueryAsync(cancellationToken);
            var newRecordId = (int)newRecordIdParam.Value;

            auditLog.EntityId = newRecordId.ToString();
            await AuditRepository.InsertWithinTransactionAsync(
                _connectionFactory,
                connection,
                transaction,
                auditLog,
                cancellationToken);

            return newRecordId;
        }, cancellationToken: cancellationToken);
    }

    public Task<int> UpdateWithAuditAsync(
        SensitiveRecord record,
        string userRole,
        int userDepartmentId,
        AuditLog auditLog,
        CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteInTransactionAsync(async (connection, transaction) =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Records_Update", transaction);

            command.Parameters.Add(SqlParameterHelper.CreateInt("@RecordId", record.RecordId));
            AddRecordPayloadParameters(command, record);
            command.Parameters.Add(SqlParameterHelper.CreateInt("@DepartmentId", record.DepartmentId));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UpdatedByUserId", record.UpdatedByUserId));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@UserRole", userRole, 30));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UserDepartmentId", userDepartmentId));

            var rowsAffectedParam = SqlParameterHelper.CreateIntOutput("@RowsAffected");
            command.Parameters.Add(rowsAffectedParam);

            await command.ExecuteNonQueryAsync(cancellationToken);
            var rowsAffected = rowsAffectedParam.Value == DBNull.Value ? 0 : (int)rowsAffectedParam.Value;

            if (rowsAffected > 0)
            {
                auditLog.EntityId = record.RecordId.ToString();
                await AuditRepository.InsertWithinTransactionAsync(
                    _connectionFactory,
                    connection,
                    transaction,
                    auditLog,
                    cancellationToken);
            }

            return rowsAffected;
        }, cancellationToken: cancellationToken);
    }

    public Task<int> SoftDeleteWithAuditAsync(
        int recordId,
        int updatedByUserId,
        string userRole,
        int userDepartmentId,
        AuditLog auditLog,
        CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteInTransactionAsync(async (connection, transaction) =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Records_SoftDelete", transaction);

            command.Parameters.Add(SqlParameterHelper.CreateInt("@RecordId", recordId));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UpdatedByUserId", updatedByUserId));
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@UserRole", userRole, 30));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UserDepartmentId", userDepartmentId));

            var rowsAffectedParam = SqlParameterHelper.CreateIntOutput("@RowsAffected");
            command.Parameters.Add(rowsAffectedParam);

            await command.ExecuteNonQueryAsync(cancellationToken);
            var rowsAffected = rowsAffectedParam.Value == DBNull.Value ? 0 : (int)rowsAffectedParam.Value;

            if (rowsAffected > 0)
            {
                auditLog.EntityId = recordId.ToString();
                await AuditRepository.InsertWithinTransactionAsync(
                    _connectionFactory,
                    connection,
                    transaction,
                    auditLog,
                    cancellationToken);
            }

            return rowsAffected;
        }, cancellationToken: cancellationToken);
    }

    public Task<DashboardStats> GetDashboardStatsAsync(
        string userRole,
        int userDepartmentId,
        CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Dashboard_GetStats");
            command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@UserRole", userRole, 30));
            command.Parameters.Add(SqlParameterHelper.CreateInt("@UserDepartmentId", userDepartmentId));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new DashboardStats();
            }

            return new DashboardStats
            {
                TotalRecords = reader.GetInt32("TotalRecords"),
                HighSensitivityRecords = reader.GetInt32("HighSensitivityRecords"),
                ActiveUsersCount = reader.GetInt32("ActiveUsersCount"),
                TotalAuditLogsCount = reader.GetInt32("TotalAuditLogsCount"),
                SecurityAlertsCount = reader.GetInt32("SecurityAlertsCount"),
                DepartmentName = reader.GetString("DepartmentName"),
                DepartmentCode = reader.GetString("DepartmentCode")
            };
        }, cancellationToken);
    }

    private static void AddRecordPayloadParameters(SqlCommand command, SensitiveRecord record)
    {
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@RecordCode", record.RecordCode, 32));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@FullName", record.FullName, 120));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@ClassificationLevel", record.ClassificationLevel, 30));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@ContactEmail", record.ContactEmail, 150));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@ContactPhone", record.ContactPhone, 30));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@NationalIdOrRef", record.NationalIdOrRef, 64));
        command.Parameters.Add(SqlParameterHelper.CreateNVarChar("@Notes", record.Notes, 1000));
    }

    private static SensitiveRecord MapSensitiveRecord(SqlDataReader reader)
    {
        return new SensitiveRecord
        {
            RecordId = reader.GetInt32("RecordId"),
            RecordCode = reader.GetString("RecordCode"),
            FullName = reader.GetString("FullName"),
            ClassificationLevel = reader.GetString("ClassificationLevel"),
            ContactEmail = reader.GetString("ContactEmail"),
            ContactPhone = reader.GetString("ContactPhone"),
            NationalIdOrRef = reader.GetString("NationalIdOrRef"),
            Notes = reader.GetNullableString("Notes"),
            DepartmentId = reader.GetInt32("DepartmentId"),
            DepartmentCode = reader.GetString("DepartmentCode"),
            DepartmentName = reader.GetString("DepartmentName"),
            CreatedByUserId = reader.GetInt32("CreatedByUserId"),
            CreatedByName = reader.GetString("CreatedByName"),
            UpdatedByUserId = reader.GetNullableInt32("UpdatedByUserId"),
            UpdatedByName = reader.GetNullableString("UpdatedByName"),
            IsDeleted = reader.GetBoolean("IsDeleted"),
            CreatedAt = reader.GetDateTime("CreatedAt"),
            UpdatedAt = reader.GetDateTime("UpdatedAt")
        };
    }
}
