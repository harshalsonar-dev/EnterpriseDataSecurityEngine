using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;

namespace EnterpriseDataSecurityEngine.BusinessLogic.Services;

public interface IAuditService
{
    Task<long> LogEventAsync(
        int? userId,
        string? userEmail,
        string? userRole,
        int? departmentId,
        string actionType,
        string entityName,
        string? entityId,
        string severity,
        string? ipAddress,
        string details,
        CancellationToken cancellationToken = default);

    Task<PagedResult<AuditLog>> GetPagedLogsAsync(
        string? searchTerm,
        string? severity,
        string? actionType,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditLog>> GetRecentLogsAsync(
        CurrentUserContext user,
        int topN = 8,
        CancellationToken cancellationToken = default);
}

public sealed class AuditService : IAuditService
{
    private readonly IAuditRepository _auditRepository;

    public AuditService(IAuditRepository auditRepository)
    {
        _auditRepository = auditRepository;
    }

    public Task<long> LogEventAsync(
        int? userId,
        string? userEmail,
        string? userRole,
        int? departmentId,
        string actionType,
        string entityName,
        string? entityId,
        string severity,
        string? ipAddress,
        string details,
        CancellationToken cancellationToken = default)
    {
        var entry = new AuditLog
        {
            UserId = userId,
            UserEmail = userEmail,
            UserRole = userRole,
            DepartmentId = departmentId,
            ActionType = actionType,
            EntityName = entityName,
            EntityId = entityId,
            Severity = severity,
            IpAddress = ipAddress,
            Details = details.Length > 1000 ? details[..1000] : details
        };

        return _auditRepository.InsertAsync(entry, cancellationToken);
    }

    public Task<PagedResult<AuditLog>> GetPagedLogsAsync(
        string? searchTerm,
        string? severity,
        string? actionType,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(searchTerm) ? null : searchTerm.Trim();
        var normalizedSeverity = string.IsNullOrWhiteSpace(severity) ? null : severity.Trim();
        var normalizedActionType = string.IsNullOrWhiteSpace(actionType) ? null : actionType.Trim().ToUpperInvariant();

        return _auditRepository.GetPagedAsync(
            normalizedSearch,
            normalizedSeverity,
            normalizedActionType,
            pageNumber,
            pageSize,
            cancellationToken);
    }

    public Task<IReadOnlyList<AuditLog>> GetRecentLogsAsync(
        CurrentUserContext user,
        int topN = 8,
        CancellationToken cancellationToken = default)
    {
        return _auditRepository.GetRecentAsync(user.Role, user.DepartmentId, topN, cancellationToken);
    }
}
