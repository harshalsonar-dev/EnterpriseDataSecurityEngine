using EnterpriseDataSecurityEngine.BusinessLogic;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.BusinessLogic.Validation;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using EnterpriseDataSecurityEngine.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace EnterpriseDataSecurityEngine.Tests.Models;

public sealed class UserModelTests
{
    private readonly InMemoryDepartmentRepository _deptRepo = new();
    private readonly InMemoryAuditRepository _auditRepo = new();
    private readonly InMemoryUserRepository _userRepo;
    private readonly AuthService _authService;
    private readonly UserValidator _validator = new();

    public UserModelTests()
    {
        _userRepo = new InMemoryUserRepository(_auditRepo, _deptRepo);
        var auditService = new AuditService(_auditRepo);
        var options = Options.Create(new SecuritySettingsOptions
        {
            BcryptWorkFactor = 10,
            MaxFailedLoginAttempts = 5,
            LockoutDurationMinutes = 15
        });
        _authService = new AuthService(_userRepo, _deptRepo, auditService, _validator, options);
    }

    private static RegisterViewModel CreateValidRegister(string email = "analyst@enterprise-sec.local", int deptId = 2) => new()
    {
        FullName = "Jordan Sterling",
        Email = email,
        Password = "Strong@Password2026!",
        ConfirmPassword = "Strong@Password2026!",
        DepartmentId = deptId
    };

    [Fact]
    public void UserEntity_DefaultState_IsInitializedSafely()
    {
        var user = new User();
        Assert.Equal("StandardUser", user.Role);
        Assert.Equal(0, user.FailedLoginAttempts);
        Assert.Null(user.LockoutEndUtc);
        Assert.Equal(string.Empty, user.Email);
    }

    [Fact]
    public void FailedLoginResult_DefaultState_IsNotLocked()
    {
        var result = new FailedLoginResult();
        Assert.False(result.IsLockedNow);
        Assert.Null(result.LockoutEndUtc);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ValidateRegistration_ValidDepartments_PassesValidation(int departmentId)
    {
        var model = CreateValidRegister($"user{departmentId}@enterprise-sec.local", departmentId);
        var errors = _validator.ValidateRegistration(model);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("  B  ")]
    public void ValidateRegistration_InvalidFullName_Fails(string fullName)
    {
        var model = CreateValidRegister();
        model.FullName = fullName;
        var errors = _validator.ValidateRegistration(model);
        Assert.Contains(errors, e => e.Field == nameof(RegisterViewModel.FullName));
    }

    [Fact]
    public void ValidateRegistration_FullNameOver100Chars_Fails()
    {
        var model = CreateValidRegister();
        model.FullName = new string('X', 101);
        var errors = _validator.ValidateRegistration(model);
        Assert.Contains(errors, e => e.Field == nameof(RegisterViewModel.FullName));
    }

    [Fact]
    public void ValidateRegistration_FullNameWithControlChars_NormalizesCleanly()
    {
        var model = CreateValidRegister();
        model.FullName = "  Alice\0   Vance  ";
        var errors = _validator.ValidateRegistration(model);
        Assert.Empty(errors);
        Assert.Equal("Alice Vance", model.FullName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("missing@domain")]
    [InlineData("@enterprise.local")]
    [InlineData("user@.com")]
    [InlineData("user name@enterprise.local")]
    public void ValidateRegistration_InvalidEmailFormats_Fail(string email)
    {
        var model = CreateValidRegister();
        model.Email = email;
        var errors = _validator.ValidateRegistration(model);
        Assert.Contains(errors, e => e.Field == nameof(RegisterViewModel.Email));
    }

    [Fact]
    public void ValidateRegistration_EmailOver150Chars_Fails()
    {
        var model = CreateValidRegister();
        model.Email = new string('a', 140) + "@enterprise.local";
        var errors = _validator.ValidateRegistration(model);
        Assert.Contains(errors, e => e.Field == nameof(RegisterViewModel.Email));
    }

    [Fact]
    public void ValidateRegistration_MixedCaseEmail_NormalizesLowercase()
    {
        var model = CreateValidRegister();
        model.Email = "  Elena.Vance@Enterprise-Sec.LOCAL ";
        var errors = _validator.ValidateRegistration(model);
        Assert.Empty(errors);
        Assert.Equal("elena.vance@enterprise-sec.local", model.Email);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Short@1")]
    [InlineData("NineChar1")]
    [InlineData("alllowercase1!")]
    [InlineData("ALLUPPERCASE1!")]
    [InlineData("NoDigitsHere!@")]
    [InlineData("NoSpecialChar123")]
    [InlineData("Has Space123!")]
    [InlineData("Has\tTab1234!")]
    [InlineData("Has\nNewline1!")]
    [InlineData("1234567890")]
    [InlineData("abcdefghij")]
    [InlineData("ABCDEFGHIJ")]
    [InlineData("!@#$%^&*()_+")]
    public void ValidateRegistration_WeakPasswords_FailPolicy(string weakPassword)
    {
        var model = CreateValidRegister();
        model.Password = weakPassword;
        model.ConfirmPassword = weakPassword;
        var errors = _validator.ValidateRegistration(model);
        Assert.Contains(errors, e => e.Field == "Password");
    }

    [Fact]
    public void ValidateRegistration_PasswordOver100Chars_Fails()
    {
        var model = CreateValidRegister();
        var tooLong = "Aa1!" + new string('x', 97);
        model.Password = tooLong;
        model.ConfirmPassword = tooLong;
        var errors = _validator.ValidateRegistration(model);
        Assert.Contains(errors, e => e.Field == "Password");
    }

    [Theory]
    [InlineData("ValidPass#2026")]
    [InlineData("C0mpl3x!Enterprise")]
    [InlineData("Secur1ty$Vault#99")]
    [InlineData("Z3roTrust*Access!")]
    [InlineData("P@ssw0rd_Long_Policy_OK")]
    public void ValidateRegistration_StrongPasswords_PassPolicy(string strongPassword)
    {
        var model = CreateValidRegister();
        model.Password = strongPassword;
        model.ConfirmPassword = strongPassword;
        var errors = _validator.ValidateRegistration(model);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("Different@1234")]
    [InlineData("")]
    [InlineData("strong@password2026!")]
    public void ValidateRegistration_ConfirmPasswordMismatch_Fails(string confirmPassword)
    {
        var model = CreateValidRegister();
        model.ConfirmPassword = confirmPassword;
        var errors = _validator.ValidateRegistration(model);
        Assert.Contains(errors, e => e.Field == nameof(RegisterViewModel.ConfirmPassword));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-99)]
    public void ValidateRegistration_NonPositiveDepartmentId_Fails(int departmentId)
    {
        var model = CreateValidRegister();
        model.DepartmentId = departmentId;
        var errors = _validator.ValidateRegistration(model);
        Assert.Contains(errors, e => e.Field == nameof(RegisterViewModel.DepartmentId));
    }

    [Theory]
    [InlineData("", "Pass")]
    [InlineData("bad-email", "Pass")]
    [InlineData("user@corp.com", "")]
    public void ValidateLogin_MissingOrInvalidInputs_Fails(string email, string password)
    {
        var errors = _validator.ValidateLogin(new LoginViewModel { Email = email, Password = password });
        Assert.NotEmpty(errors);
    }

    [Fact]
    public async Task AuthService_RegisterAsync_CreatesStandardUserWithBcryptAndAudit()
    {
        var result = await _authService.RegisterAsync(CreateValidRegister(), "127.0.0.1");

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.Equal("StandardUser", result.Data!.Role);
        Assert.True(BCrypt.Net.BCrypt.Verify("Strong@Password2026!", result.Data.PasswordHash));
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "USER_REGISTERED" && l.Severity == "Info");
    }

    [Fact]
    public async Task AuthService_RegisterAsync_DuplicateEmail_ReturnsConflictAndLogsWarning()
    {
        await _authService.RegisterAsync(CreateValidRegister("dup@enterprise-sec.local"), "10.0.0.1");
        var second = await _authService.RegisterAsync(CreateValidRegister("DUP@enterprise-sec.local"), "10.0.0.2");

        Assert.False(second.IsSuccess);
        Assert.Equal(OperationStatus.Conflict, second.Status);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "REGISTER_DUPLICATE_EMAIL" && l.Severity == "Warning");
    }

    [Fact]
    public async Task AuthService_RegisterAsync_InactiveDepartment_FailsValidation()
    {
        var result = await _authService.RegisterAsync(CreateValidRegister("inactive@enterprise-sec.local", 6), "127.0.0.1");
        Assert.Equal(OperationStatus.ValidationFailed, result.Status);
    }

    [Fact]
    public async Task AuthService_LoginAsync_UnknownEmail_ReturnsUnauthorizedAndLogsWarning()
    {
        var res = await _authService.LoginAsync(new LoginViewModel
        {
            Email = "unknown@enterprise-sec.local",
            Password = "AnyPassword123!"
        }, "127.0.0.1");

        Assert.Equal(OperationStatus.Unauthorized, res.Status);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "LOGIN_FAILED_UNKNOWN_USER");
    }

    [Fact]
    public async Task AuthService_LoginAsync_InactiveUser_ReturnsForbiddenAndLogsSecurityAlert()
    {
        await _authService.RegisterAsync(CreateValidRegister("deactivated@enterprise-sec.local"), "127.0.0.1");
        _userRepo.Store[0].IsActive = false;

        var res = await _authService.LoginAsync(new LoginViewModel
        {
            Email = "deactivated@enterprise-sec.local",
            Password = "Strong@Password2026!"
        }, "127.0.0.1");

        Assert.Equal(OperationStatus.Forbidden, res.Status);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "LOGIN_FAILED_INACTIVE" && l.Severity == "SecurityAlert");
    }

    [Fact]
    public async Task AuthService_LoginAsync_FiveFailedAttempts_LocksAccountAndBlocksValidPassword()
    {
        await _authService.RegisterAsync(CreateValidRegister("locktest@enterprise-sec.local"), "127.0.0.1");

        for (int i = 1; i <= 4; i++)
        {
            var attempt = await _authService.LoginAsync(new LoginViewModel
            {
                Email = "locktest@enterprise-sec.local",
                Password = "WrongPassword!"
            }, "127.0.0.1");
            Assert.Equal(OperationStatus.Unauthorized, attempt.Status);
        }

        var fifthAttempt = await _authService.LoginAsync(new LoginViewModel
        {
            Email = "locktest@enterprise-sec.local",
            Password = "WrongPassword!"
        }, "127.0.0.1");

        Assert.Equal(OperationStatus.LockedOut, fifthAttempt.Status);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "ACCOUNT_LOCKED" && l.Severity == "SecurityAlert");

        var validDuringLockout = await _authService.LoginAsync(new LoginViewModel
        {
            Email = "locktest@enterprise-sec.local",
            Password = "Strong@Password2026!"
        }, "127.0.0.1");

        Assert.Equal(OperationStatus.LockedOut, validDuringLockout.Status);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "LOGIN_BLOCKED_LOCKOUT" && l.Severity == "SecurityAlert");
    }

    [Fact]
    public async Task AuthService_LoginAsync_ExpiredLockout_AllowsLoginAndResetsAttempts()
    {
        await _authService.RegisterAsync(CreateValidRegister("unlock@enterprise-sec.local"), "127.0.0.1");
        _userRepo.Store[0].FailedLoginAttempts = 5;
        _userRepo.Store[0].LockoutEndUtc = DateTime.UtcNow.AddMinutes(-1);

        var res = await _authService.LoginAsync(new LoginViewModel
        {
            Email = "unlock@enterprise-sec.local",
            Password = "Strong@Password2026!"
        }, "127.0.0.1");

        Assert.True(res.IsSuccess);
        Assert.Equal(0, _userRepo.Store[0].FailedLoginAttempts);
        Assert.Null(_userRepo.Store[0].LockoutEndUtc);
        Assert.NotNull(_userRepo.Store[0].LastLoginAt);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "LOGIN_SUCCESS");
    }

    [Fact]
    public async Task AuthService_LogLogoutAsync_PersistsInfoAuditLog()
    {
        var ctx = new CurrentUserContext(7, "user@enterprise-sec.local", "Test User", "StandardUser", 2, "Finance");
        await _authService.LogLogoutAsync(ctx, "10.1.1.5");

        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "LOGOUT" && l.UserId == 7 && l.IpAddress == "10.1.1.5");
    }
}
