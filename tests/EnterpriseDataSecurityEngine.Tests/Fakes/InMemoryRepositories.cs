using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;

namespace EnterpriseDataSecurityEngine.Tests.Fakes;

public sealed class InMemoryDepartmentRepository : IDepartmentRepository
{
    private readonly List<Department> _departments = new()
    {
        new() { DepartmentId = 1, DepartmentCode = "SEC", DepartmentName = "Information Security", Description = "SOC & Governance", IsActive = true, CreatedAt = DateTime.UtcNow },
        new() { DepartmentId = 2, DepartmentCode = "FIN", DepartmentName = "Finance & Treasury", Description = "Corporate Treasury", IsActive = true, CreatedAt = DateTime.UtcNow },
        new() { DepartmentId = 3, DepartmentCode = "HRD", DepartmentName = "Human Resources", Description = "Personnel Records", IsActive = true, CreatedAt = DateTime.UtcNow },
        new() { DepartmentId = 4, DepartmentCode = "ENG", DepartmentName = "Core Engineering", Description = "Infrastructure", IsActive = true, CreatedAt = DateTime.UtcNow },
        new() { DepartmentId = 5, DepartmentCode = "LEG", DepartmentName = "Legal & Regulatory", Description = "Legal Holds", IsActive = true, CreatedAt = DateTime.UtcNow },
        new() { DepartmentId = 6, DepartmentCode = "ARC", DepartmentName = "Archived Legacy", Description = "Inactive Dept", IsActive = false, CreatedAt = DateTime.UtcNow }
    };

    public IList<Department> Store => _departments;

    public Task<IReadOnlyList<Department>> GetAllActiveAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Department> active = _departments
            .Where(d => d.IsActive)
            .OrderBy(d => d.DepartmentName)
            .ToList();
        return Task.FromResult(active);
    }

    public Task<Department?> GetByIdAsync(int departmentId, CancellationToken cancellationToken = default)
    {
        var dept = _departments.FirstOrDefault(d => d.DepartmentId == departmentId && d.IsActive);
        return Task.FromResult(dept);
    }
}

public sealed class InMemoryAuditRepository : IAuditRepository
{
    private readonly List<AuditLog> _logs = new();
    private long _nextId = 1;

    public IReadOnlyList<AuditLog> Logs => _logs;
    public bool ThrowOnInsert { get; set; }

    public Task<long> InsertAsync(AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        if (ThrowOnInsert)
        {
            throw new InvalidOperationException("Simulated SQL Audit insert failure.");
        }

        auditLog.AuditLogId = _nextId++;
        if (auditLog.CreatedAt == default)
        {
            auditLog.CreatedAt = DateTime.UtcNow;
        }
        _logs.Add(auditLog);
        return Task.FromResult(auditLog.AuditLogId);
    }

    public Task<PagedResult<AuditLog>> GetPagedAsync(
        string? searchTerm,
        string? severity,
        string? actionType,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = pageNumber < 1 ? 1 : pageNumber;
        var normalizedSize = (pageSize < 1 || pageSize > 100) ? 15 : pageSize;

        IEnumerable<AuditLog> query = _logs;

        if (severity is not null)
        {
            query = query.Where(l => string.Equals(l.Severity, severity, StringComparison.Ordinal));
        }

        if (actionType is not null)
        {
            query = query.Where(l => string.Equals(l.ActionType, actionType, StringComparison.Ordinal));
        }

        if (searchTerm is not null)
        {
            query = query.Where(l =>
                (l.UserEmail?.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ?? false) ||
                l.ActionType.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                l.EntityName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                l.Details.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = query.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.AuditLogId).ToList();
        var items = ordered.Skip((normalizedPage - 1) * normalizedSize).Take(normalizedSize).ToList();

        return Task.FromResult(new PagedResult<AuditLog>
        {
            Items = items,
            PageNumber = normalizedPage,
            PageSize = normalizedSize,
            TotalCount = ordered.Count
        });
    }

    public Task<IReadOnlyList<AuditLog>> GetRecentAsync(
        string userRole,
        int userDepartmentId,
        int topN = 8,
        CancellationToken cancellationToken = default)
    {
        var count = (topN < 1 || topN > 50) ? 8 : topN;
        IEnumerable<AuditLog> query = _logs;
        if (!string.Equals(userRole, "Admin", StringComparison.Ordinal))
        {
            query = query.Where(l => l.DepartmentId == userDepartmentId);
        }

        IReadOnlyList<AuditLog> result = query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.AuditLogId)
            .Take(count)
            .ToList();

        return Task.FromResult(result);
    }
}

public sealed class InMemoryUserRepository : IUserRepository
{
    private readonly List<User> _users = new();
    private readonly InMemoryAuditRepository _auditRepo;
    private readonly InMemoryDepartmentRepository _deptRepo;
    private int _nextId = 1;

    public InMemoryUserRepository(InMemoryAuditRepository auditRepo, InMemoryDepartmentRepository deptRepo)
    {
        _auditRepo = auditRepo;
        _deptRepo = deptRepo;
    }

    public IList<User> Store => _users;

    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = _users.FirstOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(user);
    }

    public Task<User?> GetByIdAsync(int userId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_users.FirstOrDefault(u => u.UserId == userId));
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_users.Any(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)));
    }

    public async Task<int> CreateWithAuditAsync(User user, AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        var dept = _deptRepo.Store.First(d => d.DepartmentId == user.DepartmentId);
        var newId = _nextId++;
        var clone = new User
        {
            UserId = newId,
            FullName = user.FullName,
            Email = user.Email,
            PasswordHash = user.PasswordHash,
            Role = user.Role,
            DepartmentId = user.DepartmentId,
            DepartmentCode = dept.DepartmentCode,
            DepartmentName = dept.DepartmentName,
            IsActive = user.IsActive,
            FailedLoginAttempts = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        auditLog.UserId = newId;
        auditLog.EntityId = newId.ToString();
        await _auditRepo.InsertAsync(auditLog, cancellationToken);
        _users.Add(clone);
        return newId;
    }

    public Task UpdateLoginSuccessAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = _users.FirstOrDefault(u => u.UserId == userId);
        if (user is not null)
        {
            user.FailedLoginAttempts = 0;
            user.LockoutEndUtc = null;
            user.LastLoginAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
        }
        return Task.CompletedTask;
    }

    public Task<FailedLoginResult?> RecordFailedLoginAsync(
        string email,
        int maxFailedAttempts,
        int lockoutMinutes,
        CancellationToken cancellationToken = default)
    {
        var user = _users.FirstOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));
        if (user is null)
        {
            return Task.FromResult<FailedLoginResult?>(null);
        }

        var now = DateTime.UtcNow;
        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value <= now)
        {
            user.FailedLoginAttempts = 1;
        }
        else
        {
            user.FailedLoginAttempts++;
        }

        user.LockoutEndUtc = user.FailedLoginAttempts >= maxFailedAttempts
            ? now.AddMinutes(lockoutMinutes)
            : null;
        user.UpdatedAt = now;

        return Task.FromResult<FailedLoginResult?>(new FailedLoginResult
        {
            UserId = user.UserId,
            Email = user.Email,
            Role = user.Role,
            DepartmentId = user.DepartmentId,
            FailedLoginAttempts = user.FailedLoginAttempts,
            LockoutEndUtc = user.LockoutEndUtc,
            IsLockedNow = user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > now
        });
    }
}

public sealed class InMemoryRecordRepository : IRecordRepository
{
    private readonly List<SensitiveRecord> _records = new();
    private readonly InMemoryAuditRepository _auditRepo;
    private readonly InMemoryDepartmentRepository _deptRepo;
    private readonly InMemoryUserRepository _userRepo;
    private int _nextId = 1;

    public InMemoryRecordRepository(
        InMemoryAuditRepository auditRepo,
        InMemoryDepartmentRepository deptRepo,
        InMemoryUserRepository userRepo)
    {
        _auditRepo = auditRepo;
        _deptRepo = deptRepo;
        _userRepo = userRepo;
    }

    public IList<SensitiveRecord> Store => _records;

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
        var normalizedPage = pageNumber < 1 ? 1 : pageNumber;
        var normalizedSize = (pageSize < 1 || pageSize > 100) ? 10 : pageSize;

        IEnumerable<SensitiveRecord> query = _records.Where(r => !r.IsDeleted);

        if (string.Equals(userRole, "Admin", StringComparison.Ordinal))
        {
            if (filterDepartmentId.HasValue)
            {
                query = query.Where(r => r.DepartmentId == filterDepartmentId.Value);
            }
        }
        else
        {
            query = query.Where(r => r.DepartmentId == userDepartmentId);
        }

        if (!string.IsNullOrWhiteSpace(classificationLevel))
        {
            query = query.Where(r => r.ClassificationLevel == classificationLevel);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(r =>
                r.RecordCode.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                r.FullName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                r.ContactEmail.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                r.NationalIdOrRef.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = query.OrderByDescending(r => r.UpdatedAt).ThenByDescending(r => r.RecordId).ToList();
        var items = ordered.Skip((normalizedPage - 1) * normalizedSize).Take(normalizedSize).ToList();

        return Task.FromResult(new PagedResult<SensitiveRecord>
        {
            Items = items,
            PageNumber = normalizedPage,
            PageSize = normalizedSize,
            TotalCount = ordered.Count
        });
    }

    public Task<SensitiveRecord?> GetByIdAsync(
        int recordId,
        string userRole,
        int userDepartmentId,
        CancellationToken cancellationToken = default)
    {
        var rec = _records.FirstOrDefault(r =>
            r.RecordId == recordId &&
            !r.IsDeleted &&
            (string.Equals(userRole, "Admin", StringComparison.Ordinal) || r.DepartmentId == userDepartmentId));

        return Task.FromResult(rec);
    }

    public Task<RecordOwnershipInfo?> GetOwnershipInfoAsync(int recordId, CancellationToken cancellationToken = default)
    {
        var rec = _records.FirstOrDefault(r => r.RecordId == recordId);
        if (rec is null)
        {
            return Task.FromResult<RecordOwnershipInfo?>(null);
        }

        return Task.FromResult<RecordOwnershipInfo?>(new RecordOwnershipInfo
        {
            RecordId = rec.RecordId,
            RecordCode = rec.RecordCode,
            DepartmentId = rec.DepartmentId,
            IsDeleted = rec.IsDeleted
        });
    }

    public Task<bool> RecordCodeExistsAsync(
        string recordCode,
        int? excludeRecordId = null,
        CancellationToken cancellationToken = default)
    {
        var exists = _records.Any(r =>
            string.Equals(r.RecordCode, recordCode, StringComparison.OrdinalIgnoreCase) &&
            (!excludeRecordId.HasValue || r.RecordId != excludeRecordId.Value));
        return Task.FromResult(exists);
    }

    public async Task<int> CreateWithAuditAsync(
        SensitiveRecord record,
        AuditLog auditLog,
        CancellationToken cancellationToken = default)
    {
        var dept = _deptRepo.Store.First(d => d.DepartmentId == record.DepartmentId);
        var newId = _nextId++;
        var now = DateTime.UtcNow;

        var entity = new SensitiveRecord
        {
            RecordId = newId,
            RecordCode = record.RecordCode,
            FullName = record.FullName,
            ClassificationLevel = record.ClassificationLevel,
            ContactEmail = record.ContactEmail,
            ContactPhone = record.ContactPhone,
            NationalIdOrRef = record.NationalIdOrRef,
            Notes = record.Notes,
            DepartmentId = record.DepartmentId,
            DepartmentCode = dept.DepartmentCode,
            DepartmentName = dept.DepartmentName,
            CreatedByUserId = record.CreatedByUserId,
            UpdatedByUserId = record.CreatedByUserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        auditLog.EntityId = newId.ToString();
        await _auditRepo.InsertAsync(auditLog, cancellationToken);
        _records.Add(entity);
        return newId;
    }

    public async Task<int> UpdateWithAuditAsync(
        SensitiveRecord record,
        string userRole,
        int userDepartmentId,
        AuditLog auditLog,
        CancellationToken cancellationToken = default)
    {
        var existing = _records.FirstOrDefault(r =>
            r.RecordId == record.RecordId &&
            !r.IsDeleted &&
            (string.Equals(userRole, "Admin", StringComparison.Ordinal) || r.DepartmentId == userDepartmentId));

        if (existing is null)
        {
            return 0;
        }

        var prevSnapshot = new
        {
            existing.RecordCode,
            existing.FullName,
            existing.ClassificationLevel,
            existing.ContactEmail,
            existing.ContactPhone,
            existing.NationalIdOrRef,
            existing.Notes,
            existing.DepartmentId
        };

        try
        {
            existing.RecordCode = record.RecordCode;
            existing.FullName = record.FullName;
            existing.ClassificationLevel = record.ClassificationLevel;
            existing.ContactEmail = record.ContactEmail;
            existing.ContactPhone = record.ContactPhone;
            existing.NationalIdOrRef = record.NationalIdOrRef;
            existing.Notes = record.Notes;
            if (string.Equals(userRole, "Admin", StringComparison.Ordinal))
            {
                existing.DepartmentId = record.DepartmentId;
                var dept = _deptRepo.Store.First(d => d.DepartmentId == record.DepartmentId);
                existing.DepartmentCode = dept.DepartmentCode;
                existing.DepartmentName = dept.DepartmentName;
            }
            existing.UpdatedByUserId = record.UpdatedByUserId;
            existing.UpdatedAt = DateTime.UtcNow;

            auditLog.EntityId = existing.RecordId.ToString();
            await _auditRepo.InsertAsync(auditLog, cancellationToken);
            return 1;
        }
        catch
        {
            // Simulate ACID rollback
            existing.RecordCode = prevSnapshot.RecordCode;
            existing.FullName = prevSnapshot.FullName;
            existing.ClassificationLevel = prevSnapshot.ClassificationLevel;
            existing.ContactEmail = prevSnapshot.ContactEmail;
            existing.ContactPhone = prevSnapshot.ContactPhone;
            existing.NationalIdOrRef = prevSnapshot.NationalIdOrRef;
            existing.Notes = prevSnapshot.Notes;
            existing.DepartmentId = prevSnapshot.DepartmentId;
            throw;
        }
    }

    public async Task<int> SoftDeleteWithAuditAsync(
        int recordId,
        int updatedByUserId,
        string userRole,
        int userDepartmentId,
        AuditLog auditLog,
        CancellationToken cancellationToken = default)
    {
        var existing = _records.FirstOrDefault(r =>
            r.RecordId == recordId &&
            !r.IsDeleted &&
            (string.Equals(userRole, "Admin", StringComparison.Ordinal) || r.DepartmentId == userDepartmentId));

        if (existing is null)
        {
            return 0;
        }

        auditLog.EntityId = recordId.ToString();
        await _auditRepo.InsertAsync(auditLog, cancellationToken);
        existing.IsDeleted = true;
        existing.UpdatedByUserId = updatedByUserId;
        existing.UpdatedAt = DateTime.UtcNow;
        return 1;
    }

    public Task<DashboardStats> GetDashboardStatsAsync(
        string userRole,
        int userDepartmentId,
        CancellationToken cancellationToken = default)
    {
        var isAdmin = string.Equals(userRole, "Admin", StringComparison.Ordinal);
        var scopedRecords = _records.Where(r => !r.IsDeleted && (isAdmin || r.DepartmentId == userDepartmentId)).ToList();
        var scopedUsers = _userRepo.Store.Where(u => u.IsActive && (isAdmin || u.DepartmentId == userDepartmentId)).ToList();
        var scopedAudits = _auditRepo.Logs.Where(a => isAdmin || a.DepartmentId == userDepartmentId).ToList();
        var dept = _deptRepo.Store.FirstOrDefault(d => d.DepartmentId == userDepartmentId);

        return Task.FromResult(new DashboardStats
        {
            TotalRecords = scopedRecords.Count,
            HighSensitivityRecords = scopedRecords.Count(r => r.ClassificationLevel is "Confidential" or "Restricted"),
            ActiveUsersCount = scopedUsers.Count,
            TotalAuditLogsCount = scopedAudits.Count,
            SecurityAlertsCount = scopedAudits.Count(a => a.Severity == "SecurityAlert"),
            DepartmentName = dept?.DepartmentName ?? string.Empty,
            DepartmentCode = dept?.DepartmentCode ?? string.Empty
        });
    }
}
