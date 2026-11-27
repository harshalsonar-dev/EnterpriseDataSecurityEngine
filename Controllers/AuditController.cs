using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseDataSecurityEngine.Controllers;

[Authorize(Roles = "Admin")]
public sealed class AuditController : BaseController
{
    private readonly IAuditService _auditService;

    public AuditController(IAuditService auditService)
    {
        _auditService = auditService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchTerm,
        string? severity,
        string? actionType,
        int page = 1,
        int pageSize = 15,
        CancellationToken cancellationToken = default)
    {
        var logs = await _auditService.GetPagedLogsAsync(
            searchTerm,
            severity,
            actionType,
            page,
            pageSize,
            cancellationToken);

        var model = new AuditLogListViewModel
        {
            Logs = logs,
            SearchTerm = searchTerm?.Trim(),
            Severity = severity?.Trim(),
            ActionType = actionType?.Trim()
        };

        return View(model);
    }
}
