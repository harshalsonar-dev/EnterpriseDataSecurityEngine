using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseDataSecurityEngine.Controllers;

[Authorize]
public sealed class DashboardController : BaseController
{
    private readonly IRecordService _recordService;

    public DashboardController(IRecordService recordService)
    {
        _recordService = recordService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var currentUser = GetRequiredCurrentUser();
        var model = await _recordService.GetDashboardAsync(currentUser, cancellationToken);
        return View(model);
    }
}
