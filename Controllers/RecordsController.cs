using EnterpriseDataSecurityEngine.BusinessLogic;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.Models.Entities;
using EnterpriseDataSecurityEngine.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseDataSecurityEngine.Controllers;

[Authorize]
public sealed class RecordsController : BaseController
{
    private readonly IRecordService _recordService;
    private readonly IAuditService _auditService;

    public RecordsController(IRecordService recordService, IAuditService auditService)
    {
        _recordService = recordService;
        _auditService = auditService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchTerm,
        string? classificationLevel,
        int? filterDepartmentId,
        int page = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var currentUser = GetRequiredCurrentUser();
        var model = await _recordService.GetPagedRecordsAsync(
            currentUser,
            searchTerm,
            classificationLevel,
            filterDepartmentId,
            page,
            pageSize,
            cancellationToken);

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var currentUser = GetRequiredCurrentUser();
        var result = await _recordService.GetRecordByIdAsync(id, currentUser, GetClientIpAddress(), cancellationToken);

        if (result.Status == OperationStatus.Forbidden)
        {
            return ForbiddenView(result.Message ?? "Cross-department access blocked.");
        }

        if (!result.IsSuccess || result.Data is null)
        {
            TempData["ErrorMessage"] = result.Message ?? "Requested record was not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(MapToViewModel(result.Data));
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var currentUser = GetRequiredCurrentUser();
        var departments = await _recordService.GetDepartmentsForUserAsync(currentUser, cancellationToken);

        return View(new RecordViewModel
        {
            DepartmentId = currentUser.DepartmentId,
            DepartmentName = currentUser.DepartmentName,
            ClassificationLevel = "Confidential",
            AvailableDepartments = departments
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RecordViewModel model, CancellationToken cancellationToken)
    {
        var currentUser = GetRequiredCurrentUser();

        if (!ModelState.IsValid)
        {
            model.AvailableDepartments = await _recordService.GetDepartmentsForUserAsync(currentUser, cancellationToken);
            return View(model);
        }

        var result = await _recordService.CreateRecordAsync(model, currentUser, GetClientIpAddress(), cancellationToken);

        if (result.Status == OperationStatus.Forbidden)
        {
            return ForbiddenView(result.Message ?? "Cross-department creation blocked.");
        }

        if (!result.IsSuccess)
        {
            ApplyServiceErrors(result);
            model.AvailableDepartments = await _recordService.GetDepartmentsForUserAsync(currentUser, cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message ?? "Record created and audited.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var currentUser = GetRequiredCurrentUser();
        var result = await _recordService.GetRecordByIdAsync(id, currentUser, GetClientIpAddress(), cancellationToken);

        if (result.Status == OperationStatus.Forbidden)
        {
            return ForbiddenView(result.Message ?? "Cross-department edit access blocked.");
        }

        if (!result.IsSuccess || result.Data is null)
        {
            TempData["ErrorMessage"] = result.Message ?? "Record not found.";
            return RedirectToAction(nameof(Index));
        }

        var vm = MapToViewModel(result.Data);
        vm.AvailableDepartments = await _recordService.GetDepartmentsForUserAsync(currentUser, cancellationToken);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RecordViewModel model, CancellationToken cancellationToken)
    {
        var currentUser = GetRequiredCurrentUser();
        model.RecordId = id;

        if (!ModelState.IsValid)
        {
            model.AvailableDepartments = await _recordService.GetDepartmentsForUserAsync(currentUser, cancellationToken);
            return View(model);
        }

        var result = await _recordService.UpdateRecordAsync(model, currentUser, GetClientIpAddress(), cancellationToken);

        if (result.Status == OperationStatus.Forbidden)
        {
            return ForbiddenView(result.Message ?? "Cross-department modification blocked.");
        }

        if (result.Status == OperationStatus.NotFound)
        {
            TempData["ErrorMessage"] = result.Message ?? "Record not found.";
            return RedirectToAction(nameof(Index));
        }

        if (!result.IsSuccess)
        {
            ApplyServiceErrors(result);
            model.AvailableDepartments = await _recordService.GetDepartmentsForUserAsync(currentUser, cancellationToken);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message ?? "Record updated and audited.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var currentUser = GetRequiredCurrentUser();
        var result = await _recordService.DeleteRecordAsync(id, currentUser, GetClientIpAddress(), cancellationToken);

        if (result.Status == OperationStatus.Forbidden)
        {
            return ForbiddenView(result.Message ?? "Cross-department deletion blocked.");
        }

        if (!result.IsSuccess)
        {
            TempData["ErrorMessage"] = result.Message ?? "Record could not be deleted.";
            return RedirectToAction(nameof(Index));
        }

        TempData["SuccessMessage"] = result.Message ?? "Record archived and audited.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Authorized endpoint for revealing masked sensitive fields with full AuditLog tracking.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reveal(int id, CancellationToken cancellationToken)
    {
        var currentUser = GetRequiredCurrentUser();
        var result = await _recordService.GetRecordByIdAsync(id, currentUser, GetClientIpAddress(), cancellationToken);

        if (result.Status == OperationStatus.Forbidden)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = result.Message });
        }

        if (!result.IsSuccess || result.Data is null)
        {
            return NotFound(new { error = result.Message ?? "Record not found." });
        }

        await _auditService.LogEventAsync(
            currentUser.UserId,
            currentUser.Email,
            currentUser.Role,
            result.Data.DepartmentId,
            "RECORD_PII_REVEALED",
            "SensitiveRecord",
            result.Data.RecordId.ToString(),
            "Info",
            GetClientIpAddress(),
            $"User '{currentUser.Email}' revealed masked PII fields for record '{result.Data.RecordCode}'.",
            cancellationToken);

        return Json(new
        {
            recordId = result.Data.RecordId,
            contactEmail = result.Data.ContactEmail,
            contactPhone = result.Data.ContactPhone,
            nationalIdOrRef = result.Data.NationalIdOrRef
        });
    }

    private static RecordViewModel MapToViewModel(SensitiveRecord record)
    {
        return new RecordViewModel
        {
            RecordId = record.RecordId,
            RecordCode = record.RecordCode,
            FullName = record.FullName,
            ClassificationLevel = record.ClassificationLevel,
            ContactEmail = record.ContactEmail,
            ContactPhone = record.ContactPhone,
            NationalIdOrRef = record.NationalIdOrRef,
            Notes = record.Notes,
            DepartmentId = record.DepartmentId,
            DepartmentName = record.DepartmentName,
            DepartmentCode = record.DepartmentCode,
            CreatedByName = record.CreatedByName,
            UpdatedByName = record.UpdatedByName,
            CreatedAt = record.CreatedAt,
            UpdatedAt = record.UpdatedAt
        };
    }
}
