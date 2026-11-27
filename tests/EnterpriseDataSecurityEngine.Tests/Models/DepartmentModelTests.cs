using EnterpriseDataSecurityEngine.BusinessLogic;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.BusinessLogic.Validation;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using EnterpriseDataSecurityEngine.Tests.Fakes;
using Microsoft.Extensions.Options;

namespace EnterpriseDataSecurityEngine.Tests.Models;

public sealed class DepartmentModelTests
{
    private readonly InMemoryDepartmentRepository _deptRepo = new();
    private readonly InMemoryAuditRepository _auditRepo = new();
    private readonly InMemoryUserRepository _userRepo;
    private readonly InMemoryRecordRepository _recordRepo;
    private readonly RecordService _recordService;
    private readonly AuthService _authService;

    public DepartmentModelTests()
    {
        _userRepo = new InMemoryUserRepository(_auditRepo, _deptRepo);
        _recordRepo = new InMemoryRecordRepository(_auditRepo, _deptRepo, _userRepo);
        var auditService = new AuditService(_auditRepo);
        _recordService = new RecordService(_recordRepo, _deptRepo, auditService, new RecordValidator());
        _authService = new AuthService(
            _userRepo,
            _deptRepo,
            auditService,
            new UserValidator(),
            Options.Create(new SecuritySettingsOptions { BcryptWorkFactor = 10 }));
    }

    [Fact]
    public void DepartmentEntity_Defaults_AreSafe()
    {
        var dept = new Department();
        Assert.Equal(0, dept.DepartmentId);
        Assert.Equal(string.Empty, dept.DepartmentCode);
        Assert.Equal(string.Empty, dept.DepartmentName);
        Assert.Null(dept.Description);
        Assert.False(dept.IsActive);
    }

    [Theory]
    [InlineData(1, "SEC", "Information Security")]
    [InlineData(2, "FIN", "Finance & Treasury")]
    [InlineData(3, "HRD", "Human Resources")]
    [InlineData(4, "ENG", "Core Engineering")]
    [InlineData(5, "LEG", "Legal & Regulatory")]
    public async Task DepartmentRepo_GetByIdAsync_ReturnsActiveDepartment(int id, string code, string name)
    {
        var dept = await _deptRepo.GetByIdAsync(id);
        Assert.NotNull(dept);
        Assert.Equal(code, dept!.DepartmentCode);
        Assert.Equal(name, dept.DepartmentName);
        Assert.True(dept.IsActive);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(6)] // Inactive ARC department
    [InlineData(999)]
    public async Task DepartmentRepo_GetByIdAsync_InactiveOrMissing_ReturnsNull(int id)
    {
        var dept = await _deptRepo.GetByIdAsync(id);
        Assert.Null(dept);
    }

    [Fact]
    public async Task DepartmentRepo_GetAllActiveAsync_ExcludesInactiveAndSortsAlphabetically()
    {
        var all = await _deptRepo.GetAllActiveAsync();
        Assert.Equal(5, all.Count);
        Assert.DoesNotContain(all, d => !d.IsActive);
        Assert.Equal(all.OrderBy(d => d.DepartmentName).Select(d => d.DepartmentName), all.Select(d => d.DepartmentName));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task RecordService_GetDepartmentsForUser_StandardUserSeesOnlyOwnDepartment(int userDeptId)
    {
        var user = new CurrentUserContext(10, "u@corp.local", "User", "StandardUser", userDeptId, "Dept");
        var depts = await _recordService.GetDepartmentsForUserAsync(user);

        Assert.Single(depts);
        Assert.Equal(userDeptId, depts[0].DepartmentId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task RecordService_GetDepartmentsForUser_AdminAlwaysSeesAllFiveActiveDepartments(int adminDeptId)
    {
        var admin = new CurrentUserContext(1, "admin@corp.local", "Admin", "Admin", adminDeptId, "Dept");
        var depts = await _recordService.GetDepartmentsForUserAsync(admin);
        Assert.Equal(5, depts.Count);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    [InlineData(1, 4)]
    [InlineData(1, 5)]
    [InlineData(2, 1)]
    [InlineData(2, 3)]
    [InlineData(2, 4)]
    [InlineData(2, 5)]
    [InlineData(3, 1)]
    [InlineData(3, 2)]
    [InlineData(3, 4)]
    [InlineData(3, 5)]
    [InlineData(4, 1)]
    [InlineData(4, 2)]
    [InlineData(4, 3)]
    [InlineData(4, 5)]
    [InlineData(5, 1)]
    [InlineData(5, 2)]
    [InlineData(5, 3)]
    [InlineData(5, 4)]
    public async Task DepartmentIsolationMatrix_StandardUserCannotReadOtherDepartmentsRecord(int ownerDeptId, int attackerDeptId)
    {
        var owner = new CurrentUserContext(ownerDeptId, $"owner{ownerDeptId}@corp.local", "Owner", "StandardUser", ownerDeptId, $"Dept {ownerDeptId}");
        var attacker = new CurrentUserContext(attackerDeptId, $"att{attackerDeptId}@corp.local", "Attacker", "StandardUser", attackerDeptId, $"Dept {attackerDeptId}");

        var created = await _recordService.CreateRecordAsync(new RecordViewModel
        {
            RecordCode = $"REC-M-{ownerDeptId}-{attackerDeptId}",
            FullName = "Matrix Subject",
            ClassificationLevel = "Restricted",
            ContactEmail = "matrix@corp.local",
            ContactPhone = "+1-555-010-2000",
            NationalIdOrRef = "MTX-998877",
            DepartmentId = ownerDeptId
        }, owner, "127.0.0.1");

        Assert.True(created.IsSuccess);

        var attempt = await _recordService.GetRecordByIdAsync(created.Data, attacker, "10.0.0.8");
        Assert.Equal(OperationStatus.Forbidden, attempt.Status);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task SameDepartment_StandardUserCanReadOwnRecord(int deptId)
    {
        var user = new CurrentUserContext(deptId, $"u{deptId}@corp.local", "User", "StandardUser", deptId, $"Dept {deptId}");
        var created = await _recordService.CreateRecordAsync(new RecordViewModel
        {
            RecordCode = $"REC-OWN-{deptId}",
            FullName = "Same Dept Subject",
            ClassificationLevel = "Internal",
            ContactEmail = "same@corp.local",
            ContactPhone = "+1-555-019-9999",
            NationalIdOrRef = "OWN-112233",
            DepartmentId = deptId
        }, user, "127.0.0.1");

        var read = await _recordService.GetRecordByIdAsync(created.Data, user, "127.0.0.1");
        Assert.True(read.IsSuccess);
        Assert.Equal(deptId, read.Data!.DepartmentId);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(77)]
    [InlineData(999)]
    public async Task AuthService_RegisterWithInactiveOrMissingDept_Fails(int badDeptId)
    {
        var res = await _authService.RegisterAsync(new RegisterViewModel
        {
            FullName = "Test User",
            Email = $"u{badDeptId}@corp.local",
            Password = "Valid@Password2026!",
            ConfirmPassword = "Valid@Password2026!",
            DepartmentId = badDeptId
        }, "127.0.0.1");

        Assert.Equal(OperationStatus.ValidationFailed, res.Status);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(77)]
    [InlineData(999)]
    public async Task RecordService_AdminCreateInInactiveOrMissingDept_Fails(int badDeptId)
    {
        var admin = new CurrentUserContext(1, "admin@corp.local", "Admin", "Admin", 1, "SEC");
        var res = await _recordService.CreateRecordAsync(new RecordViewModel
        {
            RecordCode = $"REC-BAD-{badDeptId}",
            FullName = "Bad Dept Subject",
            ClassificationLevel = "Internal",
            ContactEmail = "bad@corp.local",
            ContactPhone = "+1-555-010-2000",
            NationalIdOrRef = "BAD-1234",
            DepartmentId = badDeptId
        }, admin, "127.0.0.1");

        Assert.Equal(OperationStatus.ValidationFailed, res.Status);
    }
}
