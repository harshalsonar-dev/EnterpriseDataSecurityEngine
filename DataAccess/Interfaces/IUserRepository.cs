using EnterpriseDataSecurityEngine.Models.Entities;

namespace EnterpriseDataSecurityEngine.DataAccess.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<User?> GetByIdAsync(int userId, CancellationToken cancellationToken = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);
    Task<int> CreateWithAuditAsync(User user, AuditLog auditLog, CancellationToken cancellationToken = default);
    Task UpdateLoginSuccessAsync(int userId, CancellationToken cancellationToken = default);
    Task<FailedLoginResult?> RecordFailedLoginAsync(string email, int maxFailedAttempts, int lockoutMinutes, CancellationToken cancellationToken = default);
}
