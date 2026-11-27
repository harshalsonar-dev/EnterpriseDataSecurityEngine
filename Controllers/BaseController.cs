using System.Security.Claims;
using EnterpriseDataSecurityEngine.BusinessLogic;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseDataSecurityEngine.Controllers;

/// <summary>
/// Shared base controller providing strongly-typed user isolation context extraction
/// and centralized ServiceResult-to-ModelState mapping.
/// </summary>
public abstract class BaseController : Controller
{
    protected CurrentUserContext? TryGetCurrentUser()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userIdRaw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var deptIdRaw = User.FindFirstValue("DepartmentId");

        if (!int.TryParse(userIdRaw, out var userId) || !int.TryParse(deptIdRaw, out var departmentId))
        {
            return null;
        }

        return new CurrentUserContext(
            UserId: userId,
            Email: User.FindFirstValue(ClaimTypes.Email) ?? string.Empty,
            FullName: User.FindFirstValue(ClaimTypes.Name) ?? string.Empty,
            Role: User.FindFirstValue(ClaimTypes.Role) ?? "StandardUser",
            DepartmentId: departmentId,
            DepartmentName: User.FindFirstValue("DepartmentName") ?? string.Empty);
    }

    protected CurrentUserContext GetRequiredCurrentUser()
    {
        return TryGetCurrentUser()
            ?? throw new InvalidOperationException("Authenticated user claims are incomplete or missing.");
    }

    protected string? GetClientIpAddress()
    {
        return HttpContext.Connection.RemoteIpAddress?.ToString();
    }

    protected void ApplyServiceErrors<T>(ServiceResult<T> result)
    {
        if (result.ValidationErrors.Count > 0)
        {
            foreach (var error in result.ValidationErrors)
            {
                ModelState.AddModelError(error.Field, error.Message);
            }
            return;
        }

        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            ModelState.AddModelError(string.Empty, result.Message);
        }
    }

    protected IActionResult ForbiddenView(string reason)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        ViewData["DenialReason"] = reason;
        return View("~/Views/Account/AccessDenied.cshtml");
    }
}
