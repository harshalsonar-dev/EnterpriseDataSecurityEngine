using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.Models.Entities;
using Microsoft.Data.SqlClient;

namespace EnterpriseDataSecurityEngine.DataAccess.Repositories;

public sealed class DepartmentRepository : IDepartmentRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public DepartmentRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public Task<IReadOnlyList<Department>> GetAllActiveAsync(CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Departments_GetAll");
            var departments = new List<Department>();

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                departments.Add(MapDepartment(reader));
            }

            return (IReadOnlyList<Department>)departments;
        }, cancellationToken);
    }

    public Task<Department?> GetByIdAsync(int departmentId, CancellationToken cancellationToken = default)
    {
        return _connectionFactory.ExecuteWithRetryAsync(async connection =>
        {
            using var command = _connectionFactory.CreateStoredProcedureCommand(connection, "dbo.usp_Departments_GetById");
            command.Parameters.Add(SqlParameterHelper.CreateInt("@DepartmentId", departmentId));

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await reader.ReadAsync(cancellationToken) ? MapDepartment(reader) : null;
        }, cancellationToken);
    }

    private static Department MapDepartment(SqlDataReader reader)
    {
        return new Department
        {
            DepartmentId = reader.GetInt32("DepartmentId"),
            DepartmentCode = reader.GetString("DepartmentCode"),
            DepartmentName = reader.GetString("DepartmentName"),
            Description = reader.GetNullableString("Description"),
            IsActive = reader.GetBoolean("IsActive"),
            CreatedAt = reader.GetDateTime("CreatedAt")
        };
    }
}
