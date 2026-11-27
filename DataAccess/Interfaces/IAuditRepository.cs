using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;

namespace EnterpriseDataSecurityEngine.DataAccess.Interfaces;

public interface IAuditRepository
{
    Task<long> InsertAsync(AuditLog auditLog, CancellationToken cancellationToken = default);

    Task<PagedResult<AuditLog>> GetPagedAsync(
        string? searchTerm,
        string? severity,
        string? actionType,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditLog>> GetRecentAsync(
        string userRole,
        int userDepartmentId,
        int topN = 8,
        CancellationToken cancellationToken = default);
}
