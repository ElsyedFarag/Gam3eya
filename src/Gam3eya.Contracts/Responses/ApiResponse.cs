namespace Gam3eya.Contracts.Responses;

public class ApiResponse<T>
{
    public bool Success { get; init; }

    public int StatusCode { get; init; }

    public string Message { get; init; } = string.Empty;

    public T? Data { get; init; }

    public IReadOnlyCollection<string>? Errors { get; init; }

    public string? TraceId { get; init; }

    public DateTime Timestamp { get; init; }

    public static ApiResponse<T> Ok(
        T data,
        string message = "Request completed successfully.",
        int statusCode = 200)
    {
        return new ApiResponse<T>
        {
            Success = true,
            StatusCode = statusCode,
            Message = message,
            Data = data,
            Timestamp = DateTime.UtcNow
        };
    }

    public static ApiResponse<T> Fail(
        string message,
        IReadOnlyCollection<string>? errors = null,
        int statusCode = 400,
        string? traceId = null)
    {
        return new ApiResponse<T>
        {
            Success = false,
            StatusCode = statusCode,
            Message = message,
            Errors = errors,
            TraceId = traceId,
            Timestamp = DateTime.UtcNow
        };
    }
}

public class ApiResponse
{
    public bool Success { get; init; }

    public int StatusCode { get; init; }

    public string Message { get; init; } = string.Empty;

    public IReadOnlyCollection<string>? Errors { get; init; }

    public string? TraceId { get; init; }

    public DateTime Timestamp { get; init; }

    public static ApiResponse Ok(
        string message = "Request completed successfully.",
        int statusCode = 200)
    {
        return new ApiResponse
        {
            Success = true,
            StatusCode = statusCode,
            Message = message,
            Timestamp = DateTime.UtcNow
        };
    }

    public static ApiResponse Fail(
        string message,
        IReadOnlyCollection<string>? errors = null,
        int statusCode = 400,
        string? traceId = null)
    {
        return new ApiResponse
        {
            Success = false,
            StatusCode = statusCode,
            Message = message,
            Errors = errors,
            TraceId = traceId,
            Timestamp = DateTime.UtcNow
        };
    }
}
