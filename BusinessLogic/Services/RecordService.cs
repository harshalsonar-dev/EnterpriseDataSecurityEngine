using EnterpriseDataSecurityEngine.BusinessLogic.Validation;
using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;

namespace EnterpriseDataSecurityEngine.BusinessLogic.Services;

public interface IRecordService
{
    Task<RecordListViewModel> GetPagedRecordsAsync(
        CurrentUserContext user,
        string? searchTerm,
        string? classificationLevel,
        int? filterDepartmentId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SensitiveRecord>> GetRecordByIdAsync(
        int recordId,
        CurrentUserContext user,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<int>> CreateRecordAsync(
        RecordViewModel model,
        CurrentUserContext user,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<bool>> UpdateRecordAsync(
        RecordViewModel model,
        CurrentUserContext user,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<bool>> DeleteRecordAsync(
        int recordId,
        CurrentUserContext user,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<DashboardViewModel> GetDashboardAsync(
        CurrentUserContext user,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Department>> GetDepartmentsForUserAsync(
        CurrentUserContext user,
        CancellationToken cancellationToken = default);
}

public sealed class RecordService : IRecordService
{
    private readonly IRecordRepository _recordRepository;
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IAuditService _auditService;
    private readonly RecordValidator _validator;

    public RecordService(
        IRecordRepository recordRepository,
        IDepartmentRepository departmentRepository,
        IAuditService auditService,
        RecordValidator validator)
    {
        _recordRepository = recordRepository;
        _departmentRepository = departmentRepository;
        _auditService = auditService;
        _validator = validator;
    }

    public async Task<RecordListViewModel> GetPagedRecordsAsync(
        CurrentUserContext user,
        string? searchTerm,
        string? classificationLevel,
        int? filterDepartmentId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var sanitizedSearch = string.IsNullOrWhiteSpace(searchTerm)
            ? null
            : InputSanitizer.NormalizeSingleLine(searchTerm);

        var sanitizedClassification = !string.IsNullOrWhiteSpace(classificationLevel)
            && RecordValidator.AllowedClassifications.Contains(classificationLevel.Trim())
            ? classificationLevel.Trim()
            : null;

        // Business-layer isolation: StandardUser can never filter outside their own DepartmentId
        int? effectiveDeptFilter = user.IsAdmin ? filterDepartmentId : user.DepartmentId;

        var paged = await _recordRepository.GetPagedAsync(
            user.Role,
            user.DepartmentId,
            sanitizedSearch,
            sanitizedClassification,
            effectiveDeptFilter,
            pageNumber,
            pageSize,
            cancellationToken);

        var departments = await GetDepartmentsForUserAsync(user, cancellationToken);

        return new RecordListViewModel
        {
            Records = paged,
            SearchTerm = sanitizedSearch,
            ClassificationLevel = sanitizedClassification,
            FilterDepartmentId = effectiveDeptFilter,
            IsAdmin = user.IsAdmin,
            CurrentUserDepartmentId = user.DepartmentId,
            CurrentUserDepartmentName = user.DepartmentName,
            Departments = departments
        };
    }

    public async Task<ServiceResult<SensitiveRecord>> GetRecordByIdAsync(
        int recordId,
        CurrentUserContext user,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (recordId <= 0)
        {
            return ServiceResult<SensitiveRecord>.Fail(OperationStatus.NotFound, "Record not found.");
        }

        var record = await _recordRepository.GetByIdAsync(recordId, user.Role, user.DepartmentId, cancellationToken);
        if (record is not null)
        {
            return ServiceResult<SensitiveRecord>.Ok(record);
        }

        // Distinguish missing record vs. unauthorized cross-department ID tampering
        var ownership = await _recordRepository.GetOwnershipInfoAsync(recordId, cancellationToken);
        if (ownership is not null && !ownership.IsDeleted && !user.IsAdmin && ownership.DepartmentId != user.DepartmentId)
        {
            await LogUnauthorizedAccessAsync(user, "READ", ownership, ipAddress, cancellationToken);
            return ServiceResult<SensitiveRecord>.Fail(
                OperationStatus.Forbidden,
                "Access denied: this record belongs to an isolated department.");
        }

        return ServiceResult<SensitiveRecord>.Fail(OperationStatus.NotFound, "Requested record was not found.");
    }

    public async Task<ServiceResult<int>> CreateRecordAsync(
        RecordViewModel model,
        CurrentUserContext user,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var errors = _validator.Validate(model, user.IsAdmin);
        if (errors.Count > 0)
        {
            return ServiceResult<int>.Fail(OperationStatus.ValidationFailed, "Please correct the validation errors.", errors);
        }

        // Enforce DepartmentId isolation: StandardUser cannot inject another DepartmentId in POST payload
        if (!user.IsAdmin && model.DepartmentId != 0 && model.DepartmentId != user.DepartmentId)
        {
            await _auditService.LogEventAsync(
                user.UserId,
                user.Email,
                user.Role,
                user.DepartmentId,
                "UNAUTHORIZED_ACCESS_ATTEMPT",
                "SensitiveRecord",
                null,
                "SecurityAlert",
                ipAddress,
                $"StandardUser '{user.Email}' (Dept {user.DepartmentId}) attempted to create a record in DepartmentId {model.DepartmentId}.",
                cancellationToken);

            return ServiceResult<int>.Fail(
                OperationStatus.Forbidden,
                "Access denied: you can only create records within your assigned department.");
        }

        var targetDepartmentId = user.IsAdmin ? model.DepartmentId : user.DepartmentId;
        var department = await _departmentRepository.GetByIdAsync(targetDepartmentId, cancellationToken);
        if (department is null)
        {
            return ServiceResult<int>.Fail(
                OperationStatus.ValidationFailed,
                "Target department does not exist.",
                new[] { new ValidationFailure(nameof(model.DepartmentId), "Select an active department.") });
        }

        if (await _recordRepository.RecordCodeExistsAsync(model.RecordCode, null, cancellationToken))
        {
            return ServiceResult<int>.Fail(
                OperationStatus.Conflict,
                $"Record Code '{model.RecordCode}' is already in use.",
                new[] { new ValidationFailure(nameof(model.RecordCode), "Record Code must be unique.") });
        }

        var entity = new SensitiveRecord
        {
            RecordCode = model.RecordCode,
            FullName = model.FullName,
            ClassificationLevel = model.ClassificationLevel,
            ContactEmail = model.ContactEmail,
            ContactPhone = model.ContactPhone,
            NationalIdOrRef = model.NationalIdOrRef,
            Notes = model.Notes,
            DepartmentId = targetDepartmentId,
            CreatedByUserId = user.UserId
        };

        var auditLog = new AuditLog
        {
            UserId = user.UserId,
            UserEmail = user.Email,
            UserRole = user.Role,
            DepartmentId = targetDepartmentId,
            ActionType = "RECORD_CREATED",
            EntityName = "SensitiveRecord",
            Severity = "Info",
            IpAddress = ipAddress,
            Details = $"Created record '{entity.RecordCode}' ({entity.ClassificationLevel}) in department '{department.DepartmentName}'."
        };

        var newId = await _recordRepository.CreateWithAuditAsync(entity, auditLog, cancellationToken);
        return ServiceResult<int>.Ok(newId, $"Record '{entity.RecordCode}' created securely.");
    }

    public async Task<ServiceResult<bool>> UpdateRecordAsync(
        RecordViewModel model,
        CurrentUserContext user,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (model.RecordId <= 0)
        {
            return ServiceResult<bool>.Fail(OperationStatus.NotFound, "Record not found.");
        }

        var errors = _validator.Validate(model, user.IsAdmin);
        if (errors.Count > 0)
        {
            return ServiceResult<bool>.Fail(OperationStatus.ValidationFailed, "Please correct the validation errors.", errors);
        }

        var ownership = await _recordRepository.GetOwnershipInfoAsync(model.RecordId, cancellationToken);
        if (ownership is null || ownership.IsDeleted)
        {
            return ServiceResult<bool>.Fail(OperationStatus.NotFound, "Record not found.");
        }

        if (!user.IsAdmin && (ownership.DepartmentId != user.DepartmentId || (model.DepartmentId != 0 && model.DepartmentId != user.DepartmentId)))
        {
            await LogUnauthorizedAccessAsync(user, "UPDATE", ownership, ipAddress, cancellationToken);
            return ServiceResult<bool>.Fail(
                OperationStatus.Forbidden,
                "Access denied: cross-department record modification is prohibited and logged.");
        }

        var targetDepartmentId = user.IsAdmin ? model.DepartmentId : user.DepartmentId;
        if (user.IsAdmin && await _departmentRepository.GetByIdAsync(targetDepartmentId, cancellationToken) is null)
        {
            return ServiceResult<bool>.Fail(
                OperationStatus.ValidationFailed,
                "Target department does not exist.",
                new[] { new ValidationFailure(nameof(model.DepartmentId), "Select an active department.") });
        }

        if (await _recordRepository.RecordCodeExistsAsync(model.RecordCode, model.RecordId, cancellationToken))
        {
            return ServiceResult<bool>.Fail(
                OperationStatus.Conflict,
                $"Record Code '{model.RecordCode}' is already assigned to another record.",
                new[] { new ValidationFailure(nameof(model.RecordCode), "Record Code must be unique.") });
        }

        var entity = new SensitiveRecord
        {
            RecordId = model.RecordId,
            RecordCode = model.RecordCode,
            FullName = model.FullName,
            ClassificationLevel = model.ClassificationLevel,
            ContactEmail = model.ContactEmail,
            ContactPhone = model.ContactPhone,
            NationalIdOrRef = model.NationalIdOrRef,
            Notes = model.Notes,
            DepartmentId = targetDepartmentId,
            UpdatedByUserId = user.UserId
        };

        var auditLog = new AuditLog
        {
            UserId = user.UserId,
            UserEmail = user.Email,
            UserRole = user.Role,
            DepartmentId = targetDepartmentId,
            ActionType = "RECORD_UPDATED",
            EntityName = "SensitiveRecord",
            EntityId = model.RecordId.ToString(),
            Severity = "Info",
            IpAddress = ipAddress,
            Details = $"Updated record '{entity.RecordCode}' (Id: {entity.RecordId}, Classification: {entity.ClassificationLevel})."
        };

        var rowsAffected = await _recordRepository.UpdateWithAuditAsync(
            entity,
            user.Role,
            user.DepartmentId,
            auditLog,
            cancellationToken);

        if (rowsAffected == 0)
        {
            return ServiceResult<bool>.Fail(OperationStatus.NotFound, "Record could not be updated or was not accessible.");
        }

        return ServiceResult<bool>.Ok(true, $"Record '{entity.RecordCode}' updated and audited.");
    }

    public async Task<ServiceResult<bool>> DeleteRecordAsync(
        int recordId,
        CurrentUserContext user,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (recordId <= 0)
        {
            return ServiceResult<bool>.Fail(OperationStatus.NotFound, "Record not found.");
        }

        var ownership = await _recordRepository.GetOwnershipInfoAsync(recordId, cancellationToken);
        if (ownership is null || ownership.IsDeleted)
        {
            return ServiceResult<bool>.Fail(OperationStatus.NotFound, "Record not found.");
        }

        if (!user.IsAdmin && ownership.DepartmentId != user.DepartmentId)
        {
            await LogUnauthorizedAccessAsync(user, "DELETE", ownership, ipAddress, cancellationToken);
            return ServiceResult<bool>.Fail(
                OperationStatus.Forbidden,
                "Access denied: cross-department record deletion is prohibited and logged.");
        }

        var auditLog = new AuditLog
        {
            UserId = user.UserId,
            UserEmail = user.Email,
            UserRole = user.Role,
            DepartmentId = ownership.DepartmentId,
            ActionType = "RECORD_DELETED",
            EntityName = "SensitiveRecord",
            EntityId = recordId.ToString(),
            Severity = "Warning",
            IpAddress = ipAddress,
            Details = $"Soft-deleted record '{ownership.RecordCode}' (Id: {recordId}) inside ACID transaction."
        };

        var rowsAffected = await _recordRepository.SoftDeleteWithAuditAsync(
            recordId,
            user.UserId,
            user.Role,
            user.DepartmentId,
            auditLog,
            cancellationToken);

        if (rowsAffected == 0)
        {
            return ServiceResult<bool>.Fail(OperationStatus.NotFound, "Record not found or already deleted.");
        }

        return ServiceResult<bool>.Ok(true, $"Record '{ownership.RecordCode}' archived securely.");
    }

    public async Task<DashboardViewModel> GetDashboardAsync(
        CurrentUserContext user,
        CancellationToken cancellationToken = default)
    {
        var stats = await _recordRepository.GetDashboardStatsAsync(user.Role, user.DepartmentId, cancellationToken);
        var recentAudits = await _auditService.GetRecentLogsAsync(user, 8, cancellationToken);

        return new DashboardViewModel
        {
            Stats = stats,
            RecentAudits = recentAudits,
            CurrentUserName = user.FullName,
            CurrentUserRole = user.Role
        };
    }

    public async Task<IReadOnlyList<Department>> GetDepartmentsForUserAsync(
        CurrentUserContext user,
        CancellationToken cancellationToken = default)
    {
        var all = await _departmentRepository.GetAllActiveAsync(cancellationToken);
        if (user.IsAdmin)
        {
            return all;
        }

        return all.Where(d => d.DepartmentId == user.DepartmentId).ToList();
    }

    private Task LogUnauthorizedAccessAsync(
        CurrentUserContext user,
        string attemptedOperation,
        RecordOwnershipInfo ownership,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        return _auditService.LogEventAsync(
            user.UserId,
            user.Email,
            user.Role,
            user.DepartmentId,
            "UNAUTHORIZED_ACCESS_ATTEMPT",
            "SensitiveRecord",
            ownership.RecordId.ToString(),
            "SecurityAlert",
            ipAddress,
            $"Blocked {attemptedOperation} tampering attempt by '{user.Email}' (Dept {user.DepartmentId}) on record '{ownership.RecordCode}' belonging to Dept {ownership.DepartmentId}.",
            cancellationToken);
    }
}
