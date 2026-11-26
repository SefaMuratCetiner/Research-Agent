namespace ResearchAgent.SharedKernel;

/// <summary>Kinds of expected failure. Edges translate these to HTTP status codes or message acknowledgements.</summary>
public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    Forbidden,
    Unexpected,
}

/// <summary>An expected failure with a stable code such as <c>orchestration.run_not_found</c>.</summary>
public sealed record Error(string Code, ErrorType Type, string Message)
{
    public static readonly Error None = new(string.Empty, ErrorType.Unexpected, string.Empty);

    public static Error Validation(string code, string message) => new(code, ErrorType.Validation, message);
    public static Error NotFound(string code, string message) => new(code, ErrorType.NotFound, message);
    public static Error Conflict(string code, string message) => new(code, ErrorType.Conflict, message);
    public static Error Forbidden(string code, string message) => new(code, ErrorType.Forbidden, message);
    public static Error Unexpected(string code, string message) => new(code, ErrorType.Unexpected, message);

    /// <summary>Returns a copy with a more specific message, keeping the stable code.</summary>
    public Error WithMessage(string message) => this with { Message = message };
}
