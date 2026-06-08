namespace Cus.Api.Infrastructure;

public sealed class ApiException : Exception
{
    public ApiException(int statusCode, string message, IDictionary<string, string[]>? errors = null)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = errors;
    }

    public int StatusCode { get; }
    public IDictionary<string, string[]>? Errors { get; }

    public static ApiException BadRequest(string message, IDictionary<string, string[]>? errors = null)
        => new(StatusCodes.Status400BadRequest, message, errors);

    public static ApiException Unauthorized(string message = "Authentication required")
        => new(StatusCodes.Status401Unauthorized, message);

    public static ApiException Forbidden(string message = "Access denied")
        => new(StatusCodes.Status403Forbidden, message);

    public static ApiException NotFound(string message = "Resource not found")
        => new(StatusCodes.Status404NotFound, message);

    public static ApiException Conflict(string message)
        => new(StatusCodes.Status409Conflict, message);
}
