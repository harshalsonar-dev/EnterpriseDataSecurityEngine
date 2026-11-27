using System.Diagnostics;
using EnterpriseDataSecurityEngine.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseDataSecurityEngine.Controllers;

public sealed class HomeController : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        return RedirectToAction("Login", "Account");
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(string? correlationId = null, string? reason = null)
    {
        return View(new ErrorViewModel
        {
            RequestId = string.IsNullOrWhiteSpace(correlationId)
                ? (Activity.Current?.Id ?? HttpContext.TraceIdentifier)
                : correlationId,
            Reason = reason
        });
    }
}
