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
