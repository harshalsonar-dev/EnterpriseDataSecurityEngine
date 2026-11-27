using System.Security.Claims;
using System.Text.Json;
using EnterpriseDataSecurityEngine.BusinessLogic;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.Middleware;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using EnterpriseDataSecurityEngine.Tests.Fakes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EnterpriseDataSecurityEngine.Tests.Models;

public sealed class AuditLogModelTests
{
    private readonly InMemoryAuditRepository _auditRepo = new();
    private readonly AuditService _auditService;

    public AuditLogModelTests()
    {
        _auditService = new AuditService(_auditRepo);
    }

    [Fact]
    public void AuditLogEntity_DefaultState_IsSafe()
    {
        var log = new AuditLog();
        Assert.Equal("Info", log.Severity);
        Assert.Equal(string.Empty, log.ActionType);
        Assert.Equal(string.Empty, log.EntityName);
        Assert.Equal(string.Empty, log.Details);
    }

    [Fact]
    public void AuditLogListViewModel_DefaultState_HasEmptyPagedResult()
    {
        var vm = new AuditLogListViewModel();
        Assert.NotNull(vm.Logs);
        Assert.Empty(vm.Logs.Items);
        Assert.Null(vm.SearchTerm);
        Assert.Null(vm.Severity);
        Assert.Null(vm.ActionType);
    }

    [Theory]
    [InlineData("Info", "LOGIN_SUCCESS", "Authentication", "1")]
    [InlineData("Warning", "LOGIN_FAILED", "Authentication", "2")]
    [InlineData("SecurityAlert", "UNAUTHORIZED_ACCESS_ATTEMPT", "SensitiveRecord", "44")]
    [InlineData("Error", "UNHANDLED_SQL_EXCEPTION", "System", "trace-123")]
    [InlineData("Info", "RECORD_CREATED", "SensitiveRecord", "10")]
    [InlineData("Info", "RECORD_UPDATED", "SensitiveRecord", "10")]
    [InlineData("Warning", "RECORD_DELETED", "SensitiveRecord", "10")]
    [InlineData("Info", "RECORD_PII_REVEALED", "SensitiveRecord", "10")]
    public async Task AuditService_LogEventAsync_PersistsAllMetadata(
        string severity,
        string actionType,
        string entityName,
        string entityId)
    {
        var id = await _auditService.LogEventAsync(
            42,
            "actor@enterprise-sec.local",
            "StandardUser",
            2,
            actionType,
            entityName,
            entityId,
            severity,
            "192.168.1.10",
            $"Executed {actionType} on {entityName}");

        Assert.True(id > 0);
        var saved = Assert.Single(_auditRepo.Logs);
        Assert.Equal(severity, saved.Severity);
        Assert.Equal(actionType, saved.ActionType);
        Assert.Equal(entityName, saved.EntityName);
        Assert.Equal(entityId, saved.EntityId);
        Assert.Equal("192.168.1.10", saved.IpAddress);
    }

    [Theory]
    [InlineData(1000, 1000)]
    [InlineData(1001, 1000)]
    [InlineData(2500, 1000)]
    [InlineData(50, 50)]
    public async Task AuditService_LogEventAsync_TruncatesOversizedDetailsAt1000Chars(int inputLen, int expectedLen)
    {
        var details = new string('D', inputLen);
        await _auditService.LogEventAsync(1, "a@b.com", "Admin", 1, "TEST", "System", null, "Info", null, details);

        Assert.Equal(expectedLen, _auditRepo.Logs[0].Details.Length);
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("", "", "")]
    [InlineData("   ", "   ", "   ")]
    [InlineData(null, "   ", "")]
    [InlineData("", null, "   ")]
    public async Task AuditService_GetPagedLogsAsync_NormalizesBlankFiltersToNull(
        string? searchTerm,
        string? severity,
        string? actionType)
    {
        await _auditService.LogEventAsync(1, "admin@sec.local", "Admin", 1, "LOGIN_SUCCESS", "Auth", "1", "Info", "127.0.0.1", "Logged in");
        await _auditService.LogEventAsync(2, "fin@sec.local", "StandardUser", 2, "LOGIN_FAILED", "Auth", "2", "Warning", "127.0.0.1", "Bad pass");

        var result = await _auditService.GetPagedLogsAsync(searchTerm, severity, actionType, 1, 15);
        Assert.Equal(2, result.TotalCount);
    }

    [Theory]
    [InlineData("login_failed", 1)]
    [InlineData("  LOGIN_FAILED  ", 1)]
    [InlineData("unauthorized_access_attempt", 1)]
    [InlineData("NON_EXISTENT_ACTION", 0)]
    public async Task AuditService_GetPagedLogsAsync_NormalizesAndFiltersActionType(string actionFilter, int expectedCount)
    {
        await _auditService.LogEventAsync(1, "u1@sec.local", "StandardUser", 2, "LOGIN_FAILED", "Auth", "1", "Warning", null, "Failed");
        await _auditService.LogEventAsync(2, "u2@sec.local", "StandardUser", 2, "UNAUTHORIZED_ACCESS_ATTEMPT", "Record", "5", "SecurityAlert", null, "Blocked");

        var result = await _auditService.GetPagedLogsAsync(null, null, actionFilter, 1, 15);
        Assert.Equal(expectedCount, result.TotalCount);
    }

    [Theory]
    [InlineData("Info", 2)]
    [InlineData("Warning", 1)]
    [InlineData("SecurityAlert", 1)]
    [InlineData("Error", 1)]
    [InlineData("  SecurityAlert  ", 1)]
    public async Task AuditService_GetPagedLogsAsync_FiltersBySeverity(string severityFilter, int expectedCount)
    {
        await _auditService.LogEventAsync(1, "a@sec.local", "Admin", 1, "A1", "E", "1", "Info", null, "D1");
        await _auditService.LogEventAsync(1, "a@sec.local", "Admin", 1, "A2", "E", "2", "Info", null, "D2");
        await _auditService.LogEventAsync(2, "b@sec.local", "StandardUser", 2, "A3", "E", "3", "Warning", null, "D3");
        await _auditService.LogEventAsync(2, "b@sec.local", "StandardUser", 2, "A4", "E", "4", "SecurityAlert", null, "D4");
        await _auditService.LogEventAsync(null, null, null, null, "A5", "System", "5", "Error", null, "D5");

        var result = await _auditService.GetPagedLogsAsync(null, severityFilter, null, 1, 15);
        Assert.Equal(expectedCount, result.TotalCount);
    }

    [Theory]
    [InlineData("admin@sec.local", 2)]
    [InlineData("RECORD_CREATED", 1)]
    [InlineData("cross-department", 1)]
    [InlineData("not-present-anywhere", 0)]
    public async Task AuditService_GetPagedLogsAsync_SearchesAcrossFields(string search, int expectedCount)
    {
        await _auditService.LogEventAsync(1, "admin@sec.local", "Admin", 1, "RECORD_CREATED", "SensitiveRecord", "1", "Info", null, "Created finance item");
        await _auditService.LogEventAsync(1, "admin@sec.local", "Admin", 1, "LOGIN_SUCCESS", "Auth", "1", "Info", null, "Admin login");
        await _auditService.LogEventAsync(2, "fin@sec.local", "StandardUser", 2, "UNAUTHORIZED_ACCESS_ATTEMPT", "SensitiveRecord", "4", "SecurityAlert", null, "Blocked cross-department read");

        var result = await _auditService.GetPagedLogsAsync(search, null, null, 1, 15);
        Assert.Equal(expectedCount, result.TotalCount);
    }

    [Theory]
    [InlineData("Admin", 1, 3)]
    [InlineData("StandardUser", 2, 1)]
    [InlineData("StandardUser", 3, 1)]
    [InlineData("StandardUser", 4, 0)]
    public async Task AuditService_GetRecentLogsAsync_RespectsDepartmentScope(string role, int deptId, int expectedCount)
    {
        await _auditService.LogEventAsync(1, "a@sec.local", "Admin", 1, "SYS", "System", "1", "Info", null, "Sec");
        await _auditService.LogEventAsync(2, "f@sec.local", "StandardUser", 2, "REC", "Record", "2", "Info", null, "Fin");
        await _auditService.LogEventAsync(3, "h@sec.local", "StandardUser", 3, "REC", "Record", "3", "Info", null, "HR");

        var user = new CurrentUserContext(99, "u@sec.local", "User", role, deptId, "Dept");
        var recent = await _auditService.GetRecentLogsAsync(user, 10);
        Assert.Equal(expectedCount, recent.Count);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(5, 5)]
    public async Task AuditService_GetRecentLogsAsync_RespectsTopNLimit(int topN, int expectedCount)
    {
        for (int i = 0; i < 7; i++)
        {
            await _auditService.LogEventAsync(1, "a@sec.local", "Admin", 1, "EVT", "System", i.ToString(), "Info", null, $"Event {i}");
        }

        var admin = new CurrentUserContext(1, "a@sec.local", "Admin", "Admin", 1, "SEC");
        var recent = await _auditService.GetRecentLogsAsync(admin, topN);
        Assert.Equal(expectedCount, recent.Count);
    }

    [Theory]
    [InlineData(1, 2, 2, 3, true, false)]
    [InlineData(2, 2, 2, 3, true, true)]
    [InlineData(3, 2, 1, 3, false, true)]
    [InlineData(0, 2, 2, 3, true, false)]
    [InlineData(1, 500, 5, 1, false, false)]
    [InlineData(1, -1, 5, 1, false, false)]
    public async Task AuditService_GetPagedLogsAsync_ClampsPageBoundsAndComputesNavigation(
        int pageNumber,
        int pageSize,
        int expectedItems,
        int expectedTotalPages,
        bool expectedHasNext,
        bool expectedHasPrev)
    {
        for (int i = 1; i <= 5; i++)
        {
            await _auditService.LogEventAsync(1, "a@sec.local", "Admin", 1, "EVT", "System", i.ToString(), "Info", null, $"Log {i}");
        }

        var page = await _auditService.GetPagedLogsAsync(null, null, null, pageNumber, pageSize);
        Assert.Equal(expectedItems, page.Items.Count);
        Assert.Equal(expectedTotalPages, page.TotalPages);
        Assert.Equal(expectedHasNext, page.HasNextPage);
        Assert.Equal(expectedHasPrev, page.HasPreviousPage);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_NormalRequest_PassesThroughWithoutAlteringStatus()
    {
        var middleware = new GlobalExceptionMiddleware(
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                return Task.CompletedTask;
            },
            NullLogger<GlobalExceptionMiddleware>.Instance);

        var context = CreateHttpContext("/Dashboard/Index", isAjax: false);
        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Empty(_auditRepo.Logs);
    }

    [Theory]
    [InlineData("application/json", null, false)]
    [InlineData("text/html", "XMLHttpRequest", true)]
    public async Task GlobalExceptionMiddleware_AjaxOrJsonException_Returns500JsonWithoutStackTrace(
        string acceptHeader,
        string? xRequestedWith,
        bool isTimeout)
    {
        var middleware = new GlobalExceptionMiddleware(
            _ => throw (isTimeout ? new TimeoutException("Secret SQL server timeout at 10.0.0.5") : new InvalidOperationException("Secret stack detail")),
            NullLogger<GlobalExceptionMiddleware>.Instance);

        var context = CreateHttpContext("/Records/Reveal/4", isAjax: xRequestedWith is not null, acceptHeader: acceptHeader);
        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.DoesNotContain("Secret", body);
        Assert.DoesNotContain("at EnterpriseDataSecurityEngine", body);

        using var doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.TryGetProperty("correlationId", out var corr));
        Assert.False(string.IsNullOrWhiteSpace(corr.GetString()));
        Assert.Contains(_auditRepo.Logs, l => l.Severity == "Error");
    }

    [Theory]
    [InlineData(true, "reason=db")]
    [InlineData(false, "reason=app")]
    public async Task GlobalExceptionMiddleware_HtmlRequestException_RedirectsSafelyToErrorPage(bool isTimeout, string expectedReasonQuery)
    {
        var middleware = new GlobalExceptionMiddleware(
            _ => throw (isTimeout ? new TimeoutException("SQL drop") : new InvalidOperationException("Boom")),
            NullLogger<GlobalExceptionMiddleware>.Instance);

        var context = CreateHttpContext("/Records/Index", isAjax: false, acceptHeader: "text/html");
        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        var location = context.Response.Headers.Location.ToString();
        Assert.StartsWith("/Home/Error?", location);
        Assert.Contains(expectedReasonQuery, location);
        Assert.Contains("correlationId=", location);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_ErrorEndpointFailure_DoesNotLoopRedirect()
    {
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("Error page itself failed"),
            NullLogger<GlobalExceptionMiddleware>.Instance);

        var context = CreateHttpContext("/Home/Error", isAjax: false, acceptHeader: "text/html");
        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Contains("Correlation ID:", body);
        Assert.DoesNotContain("Error page itself failed", body);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_AuditInsertFails_StillReturnsSafeResponse()
    {
        _auditRepo.ThrowOnInsert = true;

        var middleware = new GlobalExceptionMiddleware(
            _ => throw new TimeoutException("Primary DB down"),
            NullLogger<GlobalExceptionMiddleware>.Instance);

        var context = CreateHttpContext("/Records/Index", isAjax: true);
        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_ClientAbortedRequest_DoesNotLogErrorAudit()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var middleware = new GlobalExceptionMiddleware(
            ctx => throw new OperationCanceledException(ctx.RequestAborted),
            NullLogger<GlobalExceptionMiddleware>.Instance);

        var context = CreateHttpContext("/Records/Index", isAjax: false);
        context.RequestAborted = cts.Token;

        await middleware.InvokeAsync(context);
        Assert.Empty(_auditRepo.Logs);
    }

    private DefaultHttpContext CreateHttpContext(string path, bool isAjax, string acceptHeader = "text/html")
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAuditService>(_auditService);

        var context = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
            TraceIdentifier = "corr-test-001"
        };
        context.Request.Method = "GET";
        context.Request.Path = path;
        context.Request.Headers.Accept = acceptHeader;
        if (isAjax)
        {
            context.Request.Headers["X-Requested-With"] = "XMLHttpRequest";
        }
        context.Response.Body = new MemoryStream();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "7"),
            new Claim(ClaimTypes.Email, "tester@enterprise-sec.local"),
            new Claim(ClaimTypes.Role, "StandardUser"),
            new Claim("DepartmentId", "2")
        }, "TestAuth"));

        return context;
    }
}
