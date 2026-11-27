using Orchestration.Application;
using Orchestration.Application.CancelRun;
using Orchestration.Application.RunProgress;
using Orchestration.Domain.ResearchRuns;
using ResearchAgent.Application.Abstractions.Mediator;
using ResearchAgent.Application.Abstractions.Pipeline;
using ResearchAgent.SharedKernel;

namespace Orchestration.Tests.Application;

public sealed class ApplicationModuleTests
{
    [Fact]
    public void Scanning_finds_every_orchestration_handler_validator_and_event_handler()
    {
        var registered = UseCaseScanner.Scan(typeof(ApplicationModule).Assembly);

        Assert.Contains((typeof(IRequestHandler<CancelRunCommand, Result>), typeof(CancelRunHandler)), registered);
        Assert.Contains((typeof(IDomainEventHandler<RunFinished>), typeof(RunFinishedHandler)), registered);
        Assert.Contains((typeof(IDomainEventHandler<StepSettled>), typeof(StepSettledHandler)), registered);
        Assert.Contains(registered, r => r.Service.IsGenericType && r.Service.GetGenericTypeDefinition() == typeof(IValidator<>));
        Assert.Equal(10, registered.Count(r => r.Service.IsGenericType && r.Service.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)));
        Assert.Equal(4, registered.Count(r => r.Service.IsGenericType && r.Service.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)));
        Assert.Equal(registered.Count, registered.Distinct().Count());
    }
}
