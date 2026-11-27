namespace EnterpriseDataSecurityEngine.BusinessLogic;

/// <summary>
/// Represents the authenticated principal's security and department isolation context.
/// </summary>
public sealed record CurrentUserContext(
    int UserId,
    string Email,
    string FullName,
    string Role,
    int DepartmentId,
    string DepartmentName)
{
    public bool IsAdmin => string.Equals(Role, "Admin", StringComparison.Ordinal);
}

public enum OperationStatus
{
    Success = 0,
    ValidationFailed = 1,
    Unauthorized = 2,
    Forbidden = 3,
    NotFound = 4,
    Conflict = 5,
    LockedOut = 6
}

public sealed class ServiceResult<T>
{
    public OperationStatus Status { get; init; }
    public bool IsSuccess => Status == OperationStatus.Success;
    public T? Data { get; init; }
    public string? Message { get; init; }
    public IReadOnlyList<ValidationFailure> ValidationErrors { get; init; } = Array.Empty<ValidationFailure>();

    public static ServiceResult<T> Ok(T data, string? message = null) => new()
    {
        Status = OperationStatus.Success,
        Data = data,
        Message = message
    };

    public static ServiceResult<T> Fail(OperationStatus status, string message, IReadOnlyList<ValidationFailure>? errors = null) => new()
    {
        Status = status,
        Message = message,
        ValidationErrors = errors ?? Array.Empty<ValidationFailure>()
    };
}

public sealed record ValidationFailure(string Field, string Message);
