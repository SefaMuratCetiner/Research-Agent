using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

/// <summary>Errors the sample use cases return. Owned by this test project only.</summary>
public static class SampleErrors
{
    public static readonly Error NotFound = Error.NotFound("sample.not_found", "The sample was not found.");

    public static readonly Error InvalidRequest = Error.Validation("sample.invalid_request", "The request is invalid.");
}
