using System.Diagnostics.CodeAnalysis;

namespace ResearchAgent.SharedKernel;

/// <summary>Outcome of an operation whose failure is expected and part of its contract.</summary>
public class Result
{
    protected Result(bool isSuccess, AppError error)
    {
        if (isSuccess && error != AppError.None)
        {
            throw new ArgumentException("A successful result cannot carry an error.", nameof(error));
        }

        if (!isSuccess && error == AppError.None)
        {
            throw new ArgumentException("A failed result needs an error.", nameof(error));
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public AppError Error { get; }

    public static Result Success() => new(true, AppError.None);
    public static Result Failure(AppError error) => new(false, error);
    public static Result<T> Success<T>(T value) => Result<T>.Success(value);
    public static Result<T> Failure<T>(AppError error) => Result<T>.Failure(error);

    public static implicit operator Result(AppError error) => Failure(error);
}

public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(T? value, bool isSuccess, AppError error) : base(isSuccess, error) => _value = value;

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"No value on a failed result ({Error.Code}).");

    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        value = IsSuccess ? _value! : default;
        return IsSuccess;
    }

    // Internal (CA1000): callers use Result.Success(value) and Result.Failure<T>(error), which infer T.
    internal static Result<T> Success(T value) => new(value, true, AppError.None);
    internal static new Result<T> Failure(AppError error) => new(default, false, error);

    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(AppError error) => Failure(error);
}
