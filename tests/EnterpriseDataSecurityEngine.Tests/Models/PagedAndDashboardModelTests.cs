using EnterpriseDataSecurityEngine.BusinessLogic;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.BusinessLogic.Validation;
using EnterpriseDataSecurityEngine.DataAccess;
using EnterpriseDataSecurityEngine.Models;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using EnterpriseDataSecurityEngine.Tests.Fakes;

namespace EnterpriseDataSecurityEngine.Tests.Models;

public sealed class PagedAndDashboardModelTests
{
    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(1, 10, 1)]
    [InlineData(10, 10, 1)]
    [InlineData(11, 10, 2)]
    [InlineData(25, 10, 3)]
    [InlineData(100, 15, 7)]
    [InlineData(5, 0, 0)]
    [InlineData(5, -5, 0)]
    public void PagedResult_TotalPages_ComputesAccurately(int totalCount, int pageSize, int expectedPages)
    {
        var paged = new PagedResult<string>
        {
            TotalCount = totalCount,
            PageSize = pageSize
        };
        Assert.Equal(expectedPages, paged.TotalPages);
    }

    [Theory]
    [InlineData(1, 10, 25, false, true)]
    [InlineData(2, 10, 25, true, true)]
    [InlineData(3, 10, 25, true, false)]
    [InlineData(1, 10, 5, false, false)]
    [InlineData(1, 10, 0, false, false)]
    public void PagedResult_NavigationFlags_ComputeAccurately(
        int pageNumber,
        int pageSize,
        int totalCount,
        bool expectedPrev,
        bool expectedNext)
    {
        var paged = new PagedResult<int>
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalCount = totalCount
        };

        Assert.Equal(expectedPrev, paged.HasPreviousPage);
        Assert.Equal(expectedNext, paged.HasNextPage);
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("StandardUser", false)]
    [InlineData("admin", false)]
    [InlineData("", false)]
    public void DashboardViewModel_And_CurrentUserContext_IsAdminIsExactOrdinal(string role, bool expectedIsAdmin)
    {
        var dash = new DashboardViewModel { CurrentUserRole = role };
        var ctx = new CurrentUserContext(1, "u@sec.local", "User", role, 1, "SEC");

        Assert.Equal(expectedIsAdmin, dash.IsAdmin);
        Assert.Equal(expectedIsAdmin, ctx.IsAdmin);
    }

    [Theory]
    [InlineData("corr-123", "db", true, true)]
    [InlineData("corr-123", "DB", true, true)]
    [InlineData("corr-123", "app", true, false)]
    [InlineData("corr-123", null, true, false)]
    [InlineData("", "db", false, true)]
    [InlineData(null, null, false, false)]
    public void ErrorViewModel_Flags_EvaluateCorrectly(
        string? requestId,
        string? reason,
        bool expectedShowId,
        bool expectedIsDb)
    {
        var err = new ErrorViewModel { RequestId = requestId, Reason = reason };
        Assert.Equal(expectedShowId, err.ShowRequestId);
        Assert.Equal(expectedIsDb, err.IsDatabaseIssue);
    }

    [Theory]
    [InlineData(OperationStatus.ValidationFailed)]
    [InlineData(OperationStatus.Unauthorized)]
    [InlineData(OperationStatus.Forbidden)]
    [InlineData(OperationStatus.NotFound)]
    [InlineData(OperationStatus.Conflict)]
    [InlineData(OperationStatus.LockedOut)]
    public void ServiceResult_Fail_SetsFailureState(OperationStatus status)
    {
        var res = ServiceResult<int>.Fail(status, "Failed");
        Assert.False(res.IsSuccess);
        Assert.Equal(status, res.Status);
        Assert.Equal("Failed", res.Message);
    }

    [Fact]
    public void ServiceResult_Ok_SetsSuccessState()
    {
        var res = ServiceResult<string>.Ok("payload", "Done");
        Assert.True(res.IsSuccess);
        Assert.Equal(OperationStatus.Success, res.Status);
        Assert.Equal("payload", res.Data);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    [InlineData("  hello\0world  ", "helloworld")]
    [InlineData("line1\nline2", "line1\nline2")]
    [InlineData("bell\u0007text", "belltext")]
    public void InputSanitizer_NormalizeText_StripsControlCharsPreservingNewlines(string? input, string expected)
    {
        Assert.Equal(expected, InputSanitizer.NormalizeText(input));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  alpha   beta\t\ngamma  ", "alpha beta gamma")]
    [InlineData("null\0byte", "nullbyte")]
    public void InputSanitizer_NormalizeSingleLine_CollapsesWhitespace(string? input, string expected)
    {
        Assert.Equal(expected, InputSanitizer.NormalizeSingleLine(input));
    }

    [Theory]
    [InlineData("  USER@Enterprise-Sec.LOCAL ", "user@enterprise-sec.local")]
    [InlineData(null, "")]
    public void InputSanitizer_NormalizeEmail_LowercasesAndTrims(string? input, string expected)
    {
        Assert.Equal(expected, InputSanitizer.NormalizeEmail(input));
    }

    [Theory]
    [InlineData("  rec-fin-1001  ", "REC-FIN-1001")]
    [InlineData(null, "")]
    public void InputSanitizer_NormalizeCode_UppercasesAndTrims(string? input, string expected)
    {
        Assert.Equal(expected, InputSanitizer.NormalizeCode(input));
    }

    [Fact]
    public void OptionsModels_DefaultConfigurationValues_AreProductionSafe()
    {
        var dbOpts = new DatabaseResilienceOptions();
        var secOpts = new SecuritySettingsOptions();

        Assert.Equal(3, dbOpts.MaxRetryCount);
        Assert.Equal(200, dbOpts.RetryBaseDelayMs);
        Assert.Equal(30, dbOpts.CommandTimeoutSeconds);

        Assert.Equal(11, secOpts.BcryptWorkFactor);
        Assert.Equal(5, secOpts.MaxFailedLoginAttempts);
        Assert.Equal(15, secOpts.LockoutDurationMinutes);
        Assert.Equal(30, secOpts.SessionIdleTimeoutMinutes);
        Assert.Equal(60, secOpts.CookieExpirationMinutes);
    }

    [Theory]
    [InlineData("Admin", 1, 2, 1)]
    [InlineData("StandardUser", 2, 1, 1)]
    [InlineData("StandardUser", 3, 1, 0)]
    public async Task RecordService_GetDashboardAsync_ScopesKpisByRoleAndDepartment(
        string role,
        int deptId,
        int expectedTotalRecords,
        int expectedHighSensitivity)
    {
        var deptRepo = new InMemoryDepartmentRepository();
        var auditRepo = new InMemoryAuditRepository();
        var userRepo = new InMemoryUserRepository(auditRepo, deptRepo);
        var recordRepo = new InMemoryRecordRepository(auditRepo, deptRepo, userRepo);
        var service = new RecordService(recordRepo, deptRepo, new AuditService(auditRepo), new RecordValidator());

        var finUser = new CurrentUserContext(2, "fin@sec.local", "Fin", "StandardUser", 2, "FIN");
        var hrUser = new CurrentUserContext(3, "hr@sec.local", "HR", "StandardUser", 3, "HRD");

        await service.CreateRecordAsync(new RecordViewModel
        {
            RecordCode = "REC-FIN-01",
            FullName = "Fin One",
            ClassificationLevel = "Restricted",
            ContactEmail = "f1@sec.local",
            ContactPhone = "+1-555-010-1000",
            NationalIdOrRef = "FIN-0001",
            DepartmentId = 2
        }, finUser, "127.0.0.1");

        await service.CreateRecordAsync(new RecordViewModel
        {
            RecordCode = "REC-HRD-01",
            FullName = "HR One",
            ClassificationLevel = "Internal",
            ContactEmail = "h1@sec.local",
            ContactPhone = "+1-555-010-2000",
            NationalIdOrRef = "HRD-0001",
            DepartmentId = 3
        }, hrUser, "127.0.0.1");

        var viewer = new CurrentUserContext(99, "viewer@sec.local", "Viewer", role, deptId, "Dept");
        var dashboard = await service.GetDashboardAsync(viewer);

        Assert.Equal(expectedTotalRecords, dashboard.Stats.TotalRecords);
        Assert.Equal(expectedHighSensitivity, dashboard.Stats.HighSensitivityRecords);
        Assert.NotEmpty(dashboard.Stats.DepartmentName);
    }

    [Theory]
    [InlineData(1, 2, 3, 4, 5)]
    [InlineData(10, 5, 20, 50, 2)]
    [InlineData(0, 0, 1, 0, 0)]
    public void DashboardStats_PropertyAssignment_PreservesValues(
        int total,
        int highSens,
        int activeUsers,
        int totalAudits,
        int alerts)
    {
        var stats = new DashboardStats
        {
            TotalRecords = total,
            HighSensitivityRecords = highSens,
            ActiveUsersCount = activeUsers,
            TotalAuditLogsCount = totalAudits,
            SecurityAlertsCount = alerts,
            DepartmentName = "Finance",
            DepartmentCode = "FIN"
        };

        Assert.Equal(total, stats.TotalRecords);
        Assert.Equal(highSens, stats.HighSensitivityRecords);
        Assert.Equal(activeUsers, stats.ActiveUsersCount);
        Assert.Equal(totalAudits, stats.TotalAuditLogsCount);
        Assert.Equal(alerts, stats.SecurityAlertsCount);
        Assert.Equal("Finance", stats.DepartmentName);
        Assert.Equal("FIN", stats.DepartmentCode);
    }

    [Theory]
    [InlineData("REC-1", "User 1", "Public")]
    [InlineData("REC-2", "User 2", "Internal")]
    [InlineData("REC-3", "User 3", "Confidential")]
    [InlineData("REC-4", "User 4", "Restricted")]
    public void RecordListViewModel_HoldsFilterAndPagedState(string code, string name, string classification)
    {
        var vm = new RecordListViewModel
        {
            SearchTerm = code,
            ClassificationLevel = classification,
            FilterDepartmentId = 2,
            IsAdmin = true,
            CurrentUserDepartmentId = 1,
            CurrentUserDepartmentName = "Information Security",
            Records = new PagedResult<EnterpriseDataSecurityEngine.Models.Entities.SensitiveRecord>
            {
                Items = new[]
                {
                    new EnterpriseDataSecurityEngine.Models.Entities.SensitiveRecord
                    {
                        RecordCode = code,
                        FullName = name,
                        ClassificationLevel = classification
                    }
                },
                PageNumber = 1,
                PageSize = 10,
                TotalCount = 1
            }
        };

        Assert.Single(vm.Records.Items);
        Assert.Equal(classification, vm.ClassificationLevel);
        Assert.True(vm.IsAdmin);
    }
}
