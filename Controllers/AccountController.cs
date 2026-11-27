using System.Security.Claims;
using EnterpriseDataSecurityEngine.BusinessLogic;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace EnterpriseDataSecurityEngine.Controllers;

public sealed class AccountController : BaseController
{
    private readonly IAuthService _authService;
    private readonly IAuditService _auditService;
    private readonly SecuritySettingsOptions _securityOptions;

    public AccountController(
        IAuthService authService,
        IAuditService auditService,
        IOptions<SecuritySettingsOptions> securityOptions)
    {
        _authService = authService;
        _auditService = auditService;
        _securityOptions = securityOptions.Value;
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authService.LoginAsync(model, GetClientIpAddress(), cancellationToken);
        if (!result.IsSuccess || result.Data is null)
        {
            ApplyServiceErrors(result);
            return View(model);
        }

        await SignInUserAsync(result.Data, model.RememberMe);

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return LocalRedirect(model.ReturnUrl);
        }

        TempData["SuccessMessage"] = $"Welcome back, {result.Data.FullName}. Active isolation boundary: {result.Data.DepartmentName}.";
        return RedirectToAction("Index", "Dashboard");
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Register(CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        var departments = await _authService.GetActiveDepartmentsAsync(cancellationToken);
        return View(new RegisterViewModel
        {
            AvailableDepartments = departments
        });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.AvailableDepartments = await _authService.GetActiveDepartmentsAsync(cancellationToken);
            return View(model);
        }

        var result = await _authService.RegisterAsync(model, GetClientIpAddress(), cancellationToken);
        if (!result.IsSuccess)
        {
            ApplyServiceErrors(result);
            model.AvailableDepartments = await _authService.GetActiveDepartmentsAsync(cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = "Account created and audited. You may now sign in with your corporate credentials.";
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var currentUser = TryGetCurrentUser();
        if (currentUser is not null)
        {
            await _authService.LogLogoutAsync(currentUser, GetClientIpAddress(), cancellationToken);
        }

        HttpContext.Session.Clear();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["InfoMessage"] = "You have been securely signed out.";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> AccessDenied(string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        var currentUser = TryGetCurrentUser();
        if (currentUser is not null)
        {
            await _auditService.LogEventAsync(
                currentUser.UserId,
                currentUser.Email,
                currentUser.Role,
                currentUser.DepartmentId,
                "RBAC_ACCESS_DENIED",
                "Route",
                returnUrl,
                "SecurityAlert",
                GetClientIpAddress(),
                $"User '{currentUser.Email}' ({currentUser.Role}) attempted to access restricted route '{returnUrl ?? "unknown"}'.",
                cancellationToken);
        }

        Response.StatusCode = StatusCodes.Status403Forbidden;
        ViewData["DenialReason"] = "Your role or departmental isolation policy does not permit access to this resource.";
        return View();
    }

    private async Task SignInUserAsync(User user, bool isPersistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role),
            new("DepartmentId", user.DepartmentId.ToString()),
            new("DepartmentCode", user.DepartmentCode),
            new("DepartmentName", user.DepartmentName)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        var expiration = TimeSpan.FromMinutes(Math.Max(15, _securityOptions.CookieExpirationMinutes));
        var authProperties = new AuthenticationProperties
        {
            IsPersistent = isPersistent,
            AllowRefresh = true,
            ExpiresUtc = DateTimeOffset.UtcNow.Add(expiration)
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            authProperties);

        HttpContext.Session.SetInt32("UserId", user.UserId);
        HttpContext.Session.SetString("UserRole", user.Role);
        HttpContext.Session.SetInt32("DepartmentId", user.DepartmentId);
        HttpContext.Session.SetString("DepartmentName", user.DepartmentName);
    }
}
