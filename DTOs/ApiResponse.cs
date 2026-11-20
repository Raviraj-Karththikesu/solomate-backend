namespace Solo_Mate_backend.DTOs;

public class ApiResponse
{
    public bool Success { get; init; }

    public string? Message { get; init; }

    public IReadOnlyCollection<string>? Errors { get; init; }

    public string? TraceId { get; init; }

    public static ApiResponse Succeeded(string? message = null) =>
        new() { Success = true, Message = message };

    public static ApiResponse Failed(
        IEnumerable<string> errors,
        string? message = null,
        string? traceId = null) =>
        new()
        {
            Success = false,
            Message = message,
            Errors = errors.ToArray(),
            TraceId = traceId
        };
}

public sealed class ApiResponse<T> : ApiResponse
{
    public T? Data { get; init; }

    public static ApiResponse<T> Succeeded(T data, string? message = null) =>
        new() { Success = true, Message = message, Data = data };
}
