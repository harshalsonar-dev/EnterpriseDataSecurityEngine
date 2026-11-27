using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;

namespace EnterpriseDataSecurityEngine.DataAccess.Interfaces;

public interface IRecordRepository
{
    Task<PagedResult<SensitiveRecord>> GetPagedAsync(
        string userRole,
        int userDepartmentId,
        string? searchTerm,
        string? classificationLevel,
        int? filterDepartmentId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<SensitiveRecord?> GetByIdAsync(
        int recordId,
        string userRole,
        int userDepartmentId,
        CancellationToken cancellationToken = default);

    Task<RecordOwnershipInfo?> GetOwnershipInfoAsync(int recordId, CancellationToken cancellationToken = default);

    Task<bool> RecordCodeExistsAsync(string recordCode, int? excludeRecordId = null, CancellationToken cancellationToken = default);

    Task<int> CreateWithAuditAsync(SensitiveRecord record, AuditLog auditLog, CancellationToken cancellationToken = default);

    Task<int> UpdateWithAuditAsync(
        SensitiveRecord record,
        string userRole,
        int userDepartmentId,
        AuditLog auditLog,
        CancellationToken cancellationToken = default);

    Task<int> SoftDeleteWithAuditAsync(
        int recordId,
        int updatedByUserId,
        string userRole,
        int userDepartmentId,
        AuditLog auditLog,
        CancellationToken cancellationToken = default);

    Task<DashboardStats> GetDashboardStatsAsync(string userRole, int userDepartmentId, CancellationToken cancellationToken = default);
}
