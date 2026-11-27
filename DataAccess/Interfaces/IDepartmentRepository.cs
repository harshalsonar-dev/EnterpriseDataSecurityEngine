using EnterpriseDataSecurityEngine.Models.Entities;

namespace EnterpriseDataSecurityEngine.DataAccess.Interfaces;

public interface IDepartmentRepository
{
    Task<IReadOnlyList<Department>> GetAllActiveAsync(CancellationToken cancellationToken = default);
    Task<Department?> GetByIdAsync(int departmentId, CancellationToken cancellationToken = default);
}
