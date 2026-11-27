using System.Net;
using System.Security.Claims;
using System.Text.Json;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using Microsoft.Data.SqlClient;

namespace EnterpriseDataSecurityEngine.Middleware;

/// <summary>
/// Global exception handling middleware that logs unexpected SQL connection drops
/// and runtime failures without exposing stack traces or database internals to end users.
/// </summary>
public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request {Method} {Path} was aborted by the client.", context.Request.Method, context.Request.Path);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var correlationId = context.TraceIdentifier;
        var isDatabaseFailure = exception is SqlException or TimeoutException;
        var actionType = isDatabaseFailure ? "UNHANDLED_SQL_EXCEPTION" : "UNHANDLED_EXCEPTION";

        _logger.LogError(
            exception,
            "Unhandled {Category} (CorrelationId: {CorrelationId}) on {Method} {Path}.",
            isDatabaseFailure ? "database exception" : "application exception",
            correlationId,
            context.Request.Method,
            context.Request.Path);

        await TryPersistAuditLogAsync(context, actionType, correlationId, isDatabaseFailure);

        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();

        if (IsJsonRequest(context.Request))
        {
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            context.Response.ContentType = "application/json; charset=utf-8";

            var payload = JsonSerializer.Serialize(new
            {
                error = isDatabaseFailure
                    ? "A temporary database connectivity issue occurred. Please retry shortly."
                    : "An unexpected server error occurred. Please contact Security Governance with the correlation ID.",
                correlationId
            });

            await context.Response.WriteAsync(payload);
            return;
        }

        if (!context.Request.Path.StartsWithSegments("/Home/Error", StringComparison.OrdinalIgnoreCase))
        {
            var reason = isDatabaseFailure ? "db" : "app";
            context.Response.Redirect($"/Home/Error?correlationId={Uri.EscapeDataString(correlationId)}&reason={reason}");
            return;
        }

        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync($"An unexpected error occurred. Correlation ID: {correlationId}");
    }

    private async Task TryPersistAuditLogAsync(
        HttpContext context,
        string actionType,
        string correlationId,
        bool isDatabaseFailure)
    {
        try
        {
            var auditService = context.RequestServices.GetService<IAuditService>();
            if (auditService is null)
            {
                return;
            }

            int? userId = int.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedUserId)
                ? parsedUserId
                : null;
            int? deptId = int.TryParse(context.User.FindFirstValue("DepartmentId"), out var parsedDeptId)
                ? parsedDeptId
                : null;

            await auditService.LogEventAsync(
                userId,
                context.User.FindFirstValue(ClaimTypes.Email),
                context.User.FindFirstValue(ClaimTypes.Role),
                deptId,
                actionType,
                "System",
                correlationId,
                "Error",
                context.Connection.RemoteIpAddress?.ToString(),
                $"Safe error handler intercepted {(isDatabaseFailure ? "SQL/Timeout failure" : "application exception")} on {context.Request.Method} {context.Request.Path} (CorrelationId: {correlationId}).");
        }
        catch (Exception auditEx)
        {
            _logger.LogWarning(auditEx, "Unable to persist error AuditLog for CorrelationId {CorrelationId}.", correlationId);
        }
    }

    private static bool IsJsonRequest(HttpRequest request)
    {
        if (string.Equals(request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var accept = request.Headers.Accept.ToString();
        return accept.Contains("application/json", StringComparison.OrdinalIgnoreCase);
    }
}
