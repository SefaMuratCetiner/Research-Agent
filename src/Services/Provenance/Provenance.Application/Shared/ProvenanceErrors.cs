using ResearchAgent.SharedKernel;

namespace Provenance.Application.Shared;

/// <summary>The expected failures of this module. Codes start with "provenance.".</summary>
public sealed class ProvenanceErrors : IErrorCatalog
{
    public string Prefix => "provenance";

    public IReadOnlyCollection<Error> Errors { get; } = ErrorCatalog.Collect(typeof(ProvenanceErrors));

    public static readonly Error InvalidRequest = Error.Validation("provenance.invalid_request", "The request is not valid.");
    public static readonly Error InvalidPeriod = Error.Validation("provenance.invalid_period", "'from' must be before 'to'.");
}
