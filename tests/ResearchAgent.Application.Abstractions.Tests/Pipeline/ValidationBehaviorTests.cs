using System.Diagnostics;
using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.Application.Abstractions.Tests.Fakes;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Pipeline;

public sealed class ValidationBehaviorTests
{
    private static readonly UseCaseOptions _options = new(new ActivitySource("Tests"), SampleErrors.InvalidRequest);

    [Fact]
    public async Task An_invalid_request_returns_the_catalogued_error_without_running_the_handler()
    {
        var behavior = new ValidationBehavior<SampleCommand, Result>([new SampleCommandValidator()], _options);
        var ran = false;

        var result = await behavior.Handle(new SampleCommand(" "), () =>
        {
            ran = true;
            return Task.FromResult(Result.Success());
        }, TestContext.Current.CancellationToken);

        Assert.False(ran);
        Assert.Equal("sample.invalid_request", result.Error.Code);
        Assert.Contains("Name", result.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_valid_request_runs_the_handler()
    {
        var behavior = new ValidationBehavior<SampleCommand, Result>([new SampleCommandValidator()], _options);

        var result = await behavior.Handle(new SampleCommand("ok"), () => Task.FromResult(Result.Success()), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
    }
}
