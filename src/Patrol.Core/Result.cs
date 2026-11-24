namespace Patrol.Core;

/// <summary>Expected business error with a stable code and a message for the user.</summary>
public sealed record Error(string Code, string Message);

/// <summary>Outcome of an operation that can fail for an expected reason.</summary>
public class Result
{
    protected Result(Error? error) => Error = error;

    public Error? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);

    public static Result Failure(Error error) => new(error);
}

/// <summary>Outcome that carries a value when the operation succeeds.</summary>
public sealed class Result<T> : Result
{
    private Result(T? value, Error? error) : base(error) => Value = value;

    public T? Value { get; }

    public static Result<T> Success(T value) => new(value, null);

    public static new Result<T> Failure(Error error) => new(default, error);
}
