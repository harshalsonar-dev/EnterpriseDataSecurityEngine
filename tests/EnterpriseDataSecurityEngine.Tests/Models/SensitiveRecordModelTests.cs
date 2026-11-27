using EnterpriseDataSecurityEngine.BusinessLogic;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.BusinessLogic.Validation;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using EnterpriseDataSecurityEngine.Tests.Fakes;

namespace EnterpriseDataSecurityEngine.Tests.Models;

public sealed class SensitiveRecordModelTests
{
    private readonly InMemoryDepartmentRepository _deptRepo = new();
    private readonly InMemoryAuditRepository _auditRepo = new();
    private readonly InMemoryUserRepository _userRepo;
    private readonly InMemoryRecordRepository _recordRepo;
    private readonly RecordService _recordService;
    private readonly RecordValidator _validator = new();

    private static readonly CurrentUserContext AdminUser = new(1, "admin@sec.local", "Admin", "Admin", 1, "Information Security");
    private static readonly CurrentUserContext FinanceUser = new(2, "fin@sec.local", "Finance", "StandardUser", 2, "Finance & Treasury");
    private static readonly CurrentUserContext HrUser = new(3, "hr@sec.local", "HR", "StandardUser", 3, "Human Resources");

    public SensitiveRecordModelTests()
    {
        _userRepo = new InMemoryUserRepository(_auditRepo, _deptRepo);
        _recordRepo = new InMemoryRecordRepository(_auditRepo, _deptRepo, _userRepo);
        _recordService = new RecordService(_recordRepo, _deptRepo, new AuditService(_auditRepo), _validator);
    }

    private static RecordViewModel CreateValidRecord(string code = "REC-FIN-9001", int deptId = 2) => new()
    {
        RecordCode = code,
        FullName = "Arthur Pendelton",
        ClassificationLevel = "Confidential",
        ContactEmail = "arthur@apex.com",
        ContactPhone = "+1-212-555-0148",
        NationalIdOrRef = "TAX-884-21-9043",
        Notes = "Executive signatory",
        DepartmentId = deptId
    };

    [Fact]
    public void SensitiveRecord_DefaultValues_AreSafe()
    {
        var rec = new SensitiveRecord();
        Assert.Equal("Internal", rec.ClassificationLevel);
        Assert.False(rec.IsDeleted);
        Assert.Equal(string.Empty, rec.RecordCode);
    }

    [Theory]
    [InlineData("REC-100")]
    [InlineData("rec-fin-1001")]
    [InlineData("A12")]
    [InlineData("SEC-2026-ALPHA-99")]
    [InlineData("12345678901234567890123456789012")]
    public void Validate_ValidRecordCodes_PassAndUppercase(string code)
    {
        var vm = CreateValidRecord(code);
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Empty(errors);
        Assert.Equal(code.Trim().ToUpperInvariant(), vm.RecordCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("AB")]
    [InlineData("-REC-100")]
    [InlineData("REC 100")]
    [InlineData("REC_100")]
    [InlineData("REC';DROP")]
    [InlineData("REC<script>")]
    [InlineData("123456789012345678901234567890123")]
    public void Validate_InvalidRecordCodes_Fail(string code)
    {
        var vm = CreateValidRecord(code);
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Contains(errors, e => e.Field == nameof(RecordViewModel.RecordCode));
    }

    [Theory]
    [InlineData("Public", true)]
    [InlineData("Internal", true)]
    [InlineData("Confidential", true)]
    [InlineData("Restricted", true)]
    [InlineData("TopSecret", false)]
    [InlineData("Secret", false)]
    [InlineData("", false)]
    [InlineData("public", false)]
    public void Validate_ClassificationLevels_EnforceAllowList(string level, bool expectedValid)
    {
        var vm = CreateValidRecord();
        vm.ClassificationLevel = level;
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Equal(expectedValid, errors.Count == 0);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("X", false)]
    [InlineData("Jane Doe", true)]
    public void Validate_FullNameBounds_Enforced(string name, bool expectedValid)
    {
        var vm = CreateValidRecord();
        vm.FullName = name;
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Equal(expectedValid, errors.Count == 0);
    }

    [Fact]
    public void Validate_FullNameExceeds120Chars_Fails()
    {
        var vm = CreateValidRecord();
        vm.FullName = new string('N', 121);
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Contains(errors, e => e.Field == nameof(RecordViewModel.FullName));
    }

    [Theory]
    [InlineData("valid@corp.io", true)]
    [InlineData("  UPPER@CORP.IO ", true)]
    [InlineData("bad-email", false)]
    [InlineData("missing@", false)]
    public void Validate_ContactEmail_EnforcedAndLowercased(string email, bool expectedValid)
    {
        var vm = CreateValidRecord();
        vm.ContactEmail = email;
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Equal(expectedValid, errors.Count == 0);
    }

    [Theory]
    [InlineData("+1-212-555-0148", true)]
    [InlineData("(020) 7946 0921", true)]
    [InlineData("123456", false)]
    [InlineData("abc-123-4567", false)]
    [InlineData("555-0199;DROP", false)]
    public void Validate_ContactPhone_Enforced(string phone, bool expectedValid)
    {
        var vm = CreateValidRecord();
        vm.ContactPhone = phone;
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Equal(expectedValid, errors.Count == 0);
    }

    [Theory]
    [InlineData("SSN-123-45", true)]
    [InlineData("EMP/2026.01_A", true)]
    [InlineData("AB", false)]
    [InlineData("REF WITH SPACE", false)]
    [InlineData("REF<script>", false)]
    public void Validate_NationalIdOrRef_Enforced(string reference, bool expectedValid)
    {
        var vm = CreateValidRecord();
        vm.NationalIdOrRef = reference;
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Equal(expectedValid, errors.Count == 0);
    }

    [Fact]
    public void Validate_NotesWhitespaceOnly_ConvertsToNull()
    {
        var vm = CreateValidRecord();
        vm.Notes = "   \t  ";
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Empty(errors);
        Assert.Null(vm.Notes);
    }

    [Fact]
    public void Validate_NotesOver1000Chars_Fails()
    {
        var vm = CreateValidRecord();
        vm.Notes = new string('Z', 1001);
        var errors = _validator.Validate(vm, isAdmin: false);
        Assert.Contains(errors, e => e.Field == nameof(RecordViewModel.Notes));
    }

    [Fact]
    public void Validate_AdminWithZeroDepartment_Fails()
    {
        var vm = CreateValidRecord(deptId: 0);
        var errors = _validator.Validate(vm, isAdmin: true);
        Assert.Contains(errors, e => e.Field == nameof(RecordViewModel.DepartmentId));
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData("", "—")]
    [InlineData("a@corp.com", "***@corp.com")]
    [InlineData("ab@corp.com", "a***b@corp.com")]
    [InlineData("a.pendelton@apex-holdings.com", "a***n@apex-holdings.com")]
    [InlineData("invalidemail", "***")]
    public void DataMaskingHelper_MaskEmail_MasksSafely(string? input, string expected)
    {
        Assert.Equal(expected, DataMaskingHelper.MaskEmail(input));
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData("1234", "****")]
    [InlineData("+1-212-555-0148", "+***-***-0148")]
    [InlineData("2125550148", "***-***-0148")]
    public void DataMaskingHelper_MaskPhone_MasksSafely(string? input, string expected)
    {
        Assert.Equal(expected, DataMaskingHelper.MaskPhone(input));
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData("1234", "****")]
    [InlineData("12345", "•••45")]
    [InlineData("123456", "••••56")]
    [InlineData("12345678", "••••••78")]
    [InlineData("TAX-884-21-9043", "TA••••9043")]
    public void DataMaskingHelper_MaskReference_NeverOverlapsOrLeaksShortSecrets(string? input, string expected)
    {
        Assert.Equal(expected, DataMaskingHelper.MaskReference(input));
    }

    [Fact]
    public async Task RecordService_CreateAndUpdateAndDelete_AllEmitAcidAudits()
    {
        var create = await _recordService.CreateRecordAsync(CreateValidRecord("REC-FIN-10", 2), FinanceUser, "127.0.0.1");
        Assert.True(create.IsSuccess);
        var id = create.Data;

        var updateVm = CreateValidRecord("REC-FIN-10", 2);
        updateVm.RecordId = id;
        updateVm.FullName = "Arthur Pendelton II";
        var update = await _recordService.UpdateRecordAsync(updateVm, FinanceUser, "127.0.0.1");
        Assert.True(update.IsSuccess);

        var delete = await _recordService.DeleteRecordAsync(id, FinanceUser, "127.0.0.1");
        Assert.True(delete.IsSuccess);

        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "RECORD_CREATED" && l.EntityId == id.ToString());
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "RECORD_UPDATED" && l.EntityId == id.ToString());
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "RECORD_DELETED" && l.EntityId == id.ToString());
    }

    [Fact]
    public async Task RecordService_Create_RollsBackIfAuditInsertFails()
    {
        _auditRepo.ThrowOnInsert = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _recordService.CreateRecordAsync(CreateValidRecord("REC-FIN-FAIL", 2), FinanceUser, "127.0.0.1"));

        Assert.Empty(_recordRepo.Store);
    }

    [Fact]
    public async Task RecordService_StandardUserCrossDeptRead_ReturnsForbiddenAndLogsAlert()
    {
        var created = await _recordService.CreateRecordAsync(CreateValidRecord("REC-HRD-1", 3), HrUser, "127.0.0.1");
        var readByFinance = await _recordService.GetRecordByIdAsync(created.Data, FinanceUser, "10.0.0.99");

        Assert.Equal(OperationStatus.Forbidden, readByFinance.Status);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "UNAUTHORIZED_ACCESS_ATTEMPT" && l.Severity == "SecurityAlert");
    }

    [Fact]
    public async Task RecordService_StandardUserCreateWithTamperedDepartment_ReturnsForbiddenAndLogsAlert()
    {
        var tampered = CreateValidRecord("REC-FIN-TAMP", deptId: 3);
        var res = await _recordService.CreateRecordAsync(tampered, FinanceUser, "10.0.0.99");

        Assert.Equal(OperationStatus.Forbidden, res.Status);
        Assert.Empty(_recordRepo.Store);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "UNAUTHORIZED_ACCESS_ATTEMPT" && l.Severity == "SecurityAlert");
    }

    [Fact]
    public async Task RecordService_StandardUserUpdateCrossDeptRecord_ReturnsForbiddenAndLogsAlert()
    {
        var created = await _recordService.CreateRecordAsync(CreateValidRecord("REC-HRD-2", 3), HrUser, "127.0.0.1");
        var tamperedUpdate = CreateValidRecord("REC-HRD-2", 2);
        tamperedUpdate.RecordId = created.Data;

        var res = await _recordService.UpdateRecordAsync(tamperedUpdate, FinanceUser, "10.0.0.99");
        Assert.Equal(OperationStatus.Forbidden, res.Status);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "UNAUTHORIZED_ACCESS_ATTEMPT" && l.Severity == "SecurityAlert");
    }

    [Fact]
    public async Task RecordService_StandardUserDeleteCrossDeptRecord_ReturnsForbiddenAndLogsAlert()
    {
        var created = await _recordService.CreateRecordAsync(CreateValidRecord("REC-HRD-3", 3), HrUser, "127.0.0.1");
        var res = await _recordService.DeleteRecordAsync(created.Data, FinanceUser, "10.0.0.99");

        Assert.Equal(OperationStatus.Forbidden, res.Status);
        Assert.False(_recordRepo.Store[0].IsDeleted);
        Assert.Contains(_auditRepo.Logs, l => l.ActionType == "UNAUTHORIZED_ACCESS_ATTEMPT" && l.Severity == "SecurityAlert");
    }

    [Fact]
    public async Task RecordService_DuplicateRecordCode_ReturnsConflict()
    {
        await _recordService.CreateRecordAsync(CreateValidRecord("REC-FIN-DUP", 2), FinanceUser, "127.0.0.1");
        var dup = await _recordService.CreateRecordAsync(CreateValidRecord("rec-fin-dup", 2), FinanceUser, "127.0.0.1");

        Assert.Equal(OperationStatus.Conflict, dup.Status);
    }

    [Fact]
    public async Task RecordService_AdminCanAccessAndFilterAcrossDepartments()
    {
        await _recordService.CreateRecordAsync(CreateValidRecord("REC-FIN-A", 2), FinanceUser, "127.0.0.1");
        await _recordService.CreateRecordAsync(CreateValidRecord("REC-HRD-B", 3), HrUser, "127.0.0.1");

        var allForAdmin = await _recordService.GetPagedRecordsAsync(AdminUser, null, null, null, 1, 10);
        var finForAdmin = await _recordService.GetPagedRecordsAsync(AdminUser, null, null, 2, 1, 10);
        var finForHr = await _recordService.GetPagedRecordsAsync(HrUser, null, null, 2, 1, 10);

        Assert.Equal(2, allForAdmin.Records.TotalCount);
        Assert.Single(finForAdmin.Records.Items);
        Assert.Single(finForHr.Records.Items);
        Assert.Equal(3, finForHr.Records.Items[0].DepartmentId);
    }
}
