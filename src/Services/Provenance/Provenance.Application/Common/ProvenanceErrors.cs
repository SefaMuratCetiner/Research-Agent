using ResearchAgent.SharedKernel;

namespace Provenance.Application.Common;

/// <summary>The expected failures of this module. Codes start with "provenance.".</summary>
public sealed class ProvenanceErrors : IErrorCatalog
{
    public string Prefix => "provenance";

    public IReadOnlyCollection<AppError> Errors { get; } = ErrorCatalog.Collect(typeof(ProvenanceErrors));

    public static readonly AppError InvalidRequest = AppError.Validation("provenance.invalid_request", "The request is not valid.");
    public static readonly AppError InvalidPeriod = AppError.Validation("provenance.invalid_period", "'from' must be before 'to'.");
}
