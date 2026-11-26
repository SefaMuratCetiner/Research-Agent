using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.Application.Abstractions.Tests.Fakes;
using ResearchAgent.SharedKernel;

namespace ResearchAgent.Application.Abstractions.Tests.Pipeline;

public sealed class UseCaseScannerTests
{
    [Fact]
    public void It_finds_every_handler_validator_and_event_handler_once()
    {
        var registered = UseCaseScanner.Scan(typeof(UseCaseScannerTests).Assembly);

        Assert.Equal(4, registered.Count);
        Assert.Contains((typeof(IRequestHandler<SampleCommand, Result>), typeof(SampleCommandHandler)), registered);
        Assert.Contains((typeof(IValidator<SampleCommand>), typeof(SampleCommandValidator)), registered);
        Assert.Contains((typeof(IRequestHandler<SampleQuery, Result<int>>), typeof(SampleQueryHandler)), registered);
        Assert.Contains((typeof(IDomainEventHandler<SampleEvent>), typeof(SampleEventHandler)), registered);
    }

    [Fact]
    public void The_behaviours_run_telemetry_logging_validation_transaction()
    {
        Assert.Equal(
            [typeof(TelemetryBehavior<,>), typeof(LoggingBehavior<,>), typeof(ValidationBehavior<,>), typeof(TransactionBehavior<,>)],
            UseCaseScanner.OpenBehaviors);
    }
}
