namespace DealerTrack.Application.Common;

public enum ErrorKind
{
    None,
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    TooManyRequests,
    Unavailable
}

public sealed class OperationResult
{
    public bool Success => ErrorKind == ErrorKind.None;
    public ErrorKind ErrorKind { get; private init; }
    public string? Message { get; private init; }
    public IReadOnlyDictionary<string, string> FieldErrors { get; private init; } = new Dictionary<string, string>();
    public int? RetryAfterSeconds { get; private init; }

    public static OperationResult Ok() => new();

    public static OperationResult Fail(
        ErrorKind kind,
        string message,
        IReadOnlyDictionary<string, string>? fieldErrors = null,
        int? retryAfterSeconds = null) => new()
        {
            ErrorKind = kind,
            Message = message,
            FieldErrors = fieldErrors ?? new Dictionary<string, string>(),
            RetryAfterSeconds = retryAfterSeconds
        };
}

public sealed class OperationResult<T>
{
    public bool Success => ErrorKind == ErrorKind.None;
    public T? Value { get; private init; }
    public ErrorKind ErrorKind { get; private init; }
    public string? Message { get; private init; }
    public IReadOnlyDictionary<string, string> FieldErrors { get; private init; } = new Dictionary<string, string>();
    public int? RetryAfterSeconds { get; private init; }

    public static OperationResult<T> Ok(T value) => new()
    {
        Value = value,
        ErrorKind = ErrorKind.None
    };

    public static OperationResult<T> Fail(
        ErrorKind kind,
        string message,
        IReadOnlyDictionary<string, string>? fieldErrors = null,
        int? retryAfterSeconds = null) => new()
        {
            ErrorKind = kind,
            Message = message,
            FieldErrors = fieldErrors ?? new Dictionary<string, string>(),
            RetryAfterSeconds = retryAfterSeconds
        };
}

public sealed record Actor(long UserId, DealerTrack.Domain.UserRole Role, long? DealerId);
