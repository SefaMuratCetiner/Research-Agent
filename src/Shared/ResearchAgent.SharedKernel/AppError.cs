namespace ResearchAgent.SharedKernel;

/// <summary>An expected failure with a stable code such as <c>orchestration.run_not_found</c>.</summary>
public sealed record AppError(string Code, ErrorType Type, string Message)
{
    public static readonly AppError None = new(string.Empty, ErrorType.Unexpected, string.Empty);

    public static AppError Validation(string code, string message) => new(code, ErrorType.Validation, message);
    public static AppError NotFound(string code, string message) => new(code, ErrorType.NotFound, message);
    public static AppError Conflict(string code, string message) => new(code, ErrorType.Conflict, message);
    public static AppError Forbidden(string code, string message) => new(code, ErrorType.Forbidden, message);
    public static AppError Unexpected(string code, string message) => new(code, ErrorType.Unexpected, message);

    /// <summary>Returns a copy with a more specific message, keeping the stable code.</summary>
    public AppError WithMessage(string message) => this with { Message = message };
}
