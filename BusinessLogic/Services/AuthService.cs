using EnterpriseDataSecurityEngine.BusinessLogic.Validation;
using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using Microsoft.Extensions.Options;

namespace EnterpriseDataSecurityEngine.BusinessLogic.Services;

public interface IAuthService
{
    Task<ServiceResult<User>> RegisterAsync(RegisterViewModel model, string? ipAddress, CancellationToken cancellationToken = default);
    Task<ServiceResult<User>> LoginAsync(LoginViewModel model, string? ipAddress, CancellationToken cancellationToken = default);
    Task LogLogoutAsync(CurrentUserContext user, string? ipAddress, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Department>> GetActiveDepartmentsAsync(CancellationToken cancellationToken = default);
}

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IAuditService _auditService;
    private readonly UserValidator _validator;
    private readonly SecuritySettingsOptions _securityOptions;

    public AuthService(
        IUserRepository userRepository,
        IDepartmentRepository departmentRepository,
        IAuditService auditService,
        UserValidator validator,
        IOptions<SecuritySettingsOptions> securityOptions)
    {
        _userRepository = userRepository;
        _departmentRepository = departmentRepository;
        _auditService = auditService;
        _validator = validator;
        _securityOptions = securityOptions.Value;
    }

    public Task<IReadOnlyList<Department>> GetActiveDepartmentsAsync(CancellationToken cancellationToken = default)
    {
        return _departmentRepository.GetAllActiveAsync(cancellationToken);
    }

    public async Task<ServiceResult<User>> RegisterAsync(
        RegisterViewModel model,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var errors = _validator.ValidateRegistration(model);
        if (errors.Count > 0)
        {
            return ServiceResult<User>.Fail(OperationStatus.ValidationFailed, "Please correct the validation errors.", errors);
        }

        var department = await _departmentRepository.GetByIdAsync(model.DepartmentId, cancellationToken);
        if (department is null)
        {
            return ServiceResult<User>.Fail(
                OperationStatus.ValidationFailed,
                "Selected department does not exist or is inactive.",
                new[] { new ValidationFailure(nameof(model.DepartmentId), "Select an active department.") });
        }

        if (await _userRepository.EmailExistsAsync(model.Email, cancellationToken))
        {
            await _auditService.LogEventAsync(
                null,
                model.Email,
                null,
                model.DepartmentId,
                "REGISTER_DUPLICATE_EMAIL",
                "User",
                null,
                "Warning",
                ipAddress,
                $"Registration rejected because email '{model.Email}' is already registered.",
                cancellationToken);

            return ServiceResult<User>.Fail(
                OperationStatus.Conflict,
                "An account with this email address already exists.",
                new[] { new ValidationFailure(nameof(model.Email), "Email address is already registered.") });
        }

        var workFactor = Math.Clamp(_securityOptions.BcryptWorkFactor, 10, 14);
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(model.Password, workFactor);

        var newUser = new User
        {
            FullName = model.FullName,
            Email = model.Email,
            PasswordHash = passwordHash,
            Role = "StandardUser",
            DepartmentId = department.DepartmentId,
            DepartmentCode = department.DepartmentCode,
            DepartmentName = department.DepartmentName,
            IsActive = true
        };

        var auditLog = new AuditLog
        {
            UserEmail = newUser.Email,
            UserRole = newUser.Role,
            DepartmentId = newUser.DepartmentId,
            ActionType = "USER_REGISTERED",
            EntityName = "User",
            Severity = "Info",
            IpAddress = ipAddress,
            Details = $"User '{newUser.FullName}' registered in department '{department.DepartmentName}' ({department.DepartmentCode}) with role '{newUser.Role}'."
        };

        newUser.UserId = await _userRepository.CreateWithAuditAsync(newUser, auditLog, cancellationToken);
        return ServiceResult<User>.Ok(newUser, "Registration completed successfully.");
    }

    public async Task<ServiceResult<User>> LoginAsync(
        LoginViewModel model,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var errors = _validator.ValidateLogin(model);
        if (errors.Count > 0)
        {
            return ServiceResult<User>.Fail(OperationStatus.ValidationFailed, "Enter a valid email and password.", errors);
        }

        var user = await _userRepository.GetByEmailAsync(model.Email, cancellationToken);
        if (user is null)
        {
            await _auditService.LogEventAsync(
                null,
                model.Email,
                null,
                null,
                "LOGIN_FAILED_UNKNOWN_USER",
                "Authentication",
                null,
                "Warning",
                ipAddress,
                $"Failed login attempt for unrecognized email '{model.Email}'.",
                cancellationToken);

            return ServiceResult<User>.Fail(OperationStatus.Unauthorized, "Invalid email or password.");
        }

        if (!user.IsActive)
        {
            await _auditService.LogEventAsync(
                user.UserId,
                user.Email,
                user.Role,
                user.DepartmentId,
                "LOGIN_FAILED_INACTIVE",
                "Authentication",
                user.UserId.ToString(),
                "SecurityAlert",
                ipAddress,
                $"Login attempt blocked for deactivated account '{user.Email}'.",
                cancellationToken);

            return ServiceResult<User>.Fail(OperationStatus.Forbidden, "This account has been deactivated. Contact Security Governance.");
        }

        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > DateTime.UtcNow)
        {
            await _auditService.LogEventAsync(
                user.UserId,
                user.Email,
                user.Role,
                user.DepartmentId,
                "LOGIN_BLOCKED_LOCKOUT",
                "Authentication",
                user.UserId.ToString(),
                "SecurityAlert",
                ipAddress,
                $"Login blocked while account is locked out until {user.LockoutEndUtc.Value:u}.",
                cancellationToken);

            return ServiceResult<User>.Fail(
                OperationStatus.LockedOut,
                $"Account is temporarily locked due to repeated failed attempts. Try again after {user.LockoutEndUtc.Value:HH:mm} UTC.");
        }

        var passwordValid = BCrypt.Net.BCrypt.Verify(model.Password, user.PasswordHash);
        if (!passwordValid)
        {
            var failureResult = await _userRepository.RecordFailedLoginAsync(
                user.Email,
                Math.Max(3, _securityOptions.MaxFailedLoginAttempts),
                Math.Max(1, _securityOptions.LockoutDurationMinutes),
                cancellationToken);

            var isLockedNow = failureResult?.IsLockedNow ?? false;
            var attempts = failureResult?.FailedLoginAttempts ?? (user.FailedLoginAttempts + 1);

            await _auditService.LogEventAsync(
                user.UserId,
                user.Email,
                user.Role,
                user.DepartmentId,
                isLockedNow ? "ACCOUNT_LOCKED" : "LOGIN_FAILED",
                "Authentication",
                user.UserId.ToString(),
                isLockedNow ? "SecurityAlert" : "Warning",
                ipAddress,
                isLockedNow
                    ? $"Account '{user.Email}' locked for {_securityOptions.LockoutDurationMinutes} minutes after {attempts} failed password attempts."
                    : $"Invalid password supplied for '{user.Email}' (attempt {attempts} of {_securityOptions.MaxFailedLoginAttempts}).",
                cancellationToken);

            if (isLockedNow && failureResult?.LockoutEndUtc is not null)
            {
                return ServiceResult<User>.Fail(
                    OperationStatus.LockedOut,
                    $"Account locked due to too many failed attempts. Try again after {failureResult.LockoutEndUtc.Value:HH:mm} UTC.");
            }

            return ServiceResult<User>.Fail(OperationStatus.Unauthorized, "Invalid email or password.");
        }

        await _userRepository.UpdateLoginSuccessAsync(user.UserId, cancellationToken);

        await _auditService.LogEventAsync(
            user.UserId,
            user.Email,
            user.Role,
            user.DepartmentId,
            "LOGIN_SUCCESS",
            "Authentication",
            user.UserId.ToString(),
            "Info",
            ipAddress,
            $"User '{user.Email}' ({user.Role}, Dept: {user.DepartmentCode}) authenticated successfully.",
            cancellationToken);

        return ServiceResult<User>.Ok(user, "Authentication successful.");
    }

    public Task LogLogoutAsync(CurrentUserContext user, string? ipAddress, CancellationToken cancellationToken = default)
    {
        return _auditService.LogEventAsync(
            user.UserId,
            user.Email,
            user.Role,
            user.DepartmentId,
            "LOGOUT",
            "Authentication",
            user.UserId.ToString(),
            "Info",
            ipAddress,
            $"User '{user.Email}' signed out.",
            cancellationToken);
    }
}
