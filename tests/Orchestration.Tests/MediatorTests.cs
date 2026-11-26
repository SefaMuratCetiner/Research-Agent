using Microsoft.Extensions.Logging.Abstractions;
using Orchestration.Application;
using Orchestration.Application.Abstractions;
using Orchestration.Application.Behaviors;
using Orchestration.Application.Features.CancelRun;
using Orchestration.Application.Features.GetRunStatus;
using Orchestration.Application.Runs.EventHandlers;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.SharedKernel;

namespace Orchestration.Tests;

public sealed class MediatorTests
{
    [Fact]
    public async Task Publish_runs_every_handler_for_the_event_type_in_order()
    {
        var calls = new List<string>();
        var services = new MapServiceProvider
        {
            [typeof(IEnumerable<IDomainEventHandler<RunStatusChanged>>)] = new IDomainEventHandler<RunStatusChanged>[]
            {
                new RecordingHandler<RunStatusChanged>("first", calls),
                new RecordingHandler<RunStatusChanged>("second", calls),
            },
        };

        await new Sender(services).PublishDomainEventAsync(new RunStatusChanged(Guid.NewGuid(), RunStatus.Planning, RunStatus.Researching, null), TestContext.Current.CancellationToken);

        Assert.Equal(["first", "second"], calls);
    }

    [Fact]
    public async Task Publish_without_handlers_does_nothing()
    {
        await new Sender(new MapServiceProvider()).PublishDomainEventAsync(new RunStatusChanged(Guid.NewGuid(), RunStatus.Planning, RunStatus.Researching, null), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_transaction_behaviour_commits_a_successful_command()
    {
        var unitOfWork = new FakeUnitOfWork();
        var behavior = new TransactionBehavior<CancelRunCommand, Result>(unitOfWork);

        await behavior.Handle(new CancelRunCommand(Guid.NewGuid()), () => Task.FromResult(Result.Success()), TestContext.Current.CancellationToken);

        Assert.Equal(1, unitOfWork.Commits);
        Assert.Equal(0, unitOfWork.Rollbacks);
    }

    [Fact]
    public async Task The_transaction_behaviour_rolls_back_a_failed_command()
    {
        var unitOfWork = new FakeUnitOfWork();
        var behavior = new TransactionBehavior<CancelRunCommand, Result>(unitOfWork);

        await behavior.Handle(new CancelRunCommand(Guid.NewGuid()), () => Task.FromResult(Result.Failure(OrchestrationErrors.RunNotFound)), TestContext.Current.CancellationToken);

        Assert.Equal(0, unitOfWork.Commits);
        Assert.Equal(1, unitOfWork.Rollbacks);
    }

    [Fact]
    public async Task The_transaction_behaviour_never_commits_a_query()
    {
        var unitOfWork = new FakeUnitOfWork();
        var behavior = new TransactionBehavior<GetRunStatusQuery, Result<RunStatusView>>(unitOfWork);

        await behavior.Handle(new GetRunStatusQuery(Guid.NewGuid()), () => Task.FromResult(Result.Failure<RunStatusView>(OrchestrationErrors.RunNotFound)), TestContext.Current.CancellationToken);

        Assert.Equal(0, unitOfWork.Commits + unitOfWork.Rollbacks);
    }

    [Fact]
    public async Task The_logging_behaviour_passes_the_response_through()
    {
        var behavior = new LoggingBehavior<CancelRunCommand, Result>(NullLogger<LoggingBehavior<CancelRunCommand, Result>>.Instance, new CorrelationContext());
        var failure = Result.Failure(OrchestrationErrors.RunNotFound);

        var response = await behavior.Handle(new CancelRunCommand(Guid.NewGuid()), () => Task.FromResult(failure), TestContext.Current.CancellationToken);

        Assert.Same(failure, response);
    }

    [Fact]
    public void Scanning_registers_every_handler_validator_and_event_handler()
    {
        var registered = ApplicationModule.Handlers().ToList();

        Assert.Contains(registered, r => r.Service == typeof(IRequestHandler<CancelRunCommand, Result>) && r.Implementation == typeof(CancelRunHandler));
        Assert.Contains(registered, r => r.Service == typeof(IDomainEventHandler<RunFinished>) && r.Implementation == typeof(RunFinishedHandler));
        Assert.Contains(registered, r => r.Service == typeof(IDomainEventHandler<StepSettled>) && r.Implementation == typeof(StepSettledHandler));
        Assert.Contains(registered, r => r.Service.IsGenericType && r.Service.GetGenericTypeDefinition() == typeof(IValidator<>));
        Assert.Equal(9, registered.Count(r => r.Service.IsGenericType && r.Service.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)));
        Assert.Equal(4, registered.Count(r => r.Service.IsGenericType && r.Service.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)));
        Assert.Equal(registered.Count, registered.Distinct().Count());
    }

    [Fact]
    public void The_correlation_id_can_be_set_once_per_scope()
    {
        var context = new CorrelationContext();
        var id = Guid.NewGuid();
        context.Set(id);
        context.Set(id);

        Assert.Equal(id, context.CorrelationId);
        Assert.Throws<InvalidOperationException>(() => context.Set(Guid.NewGuid()));
    }

    [Fact]
    public void Error_catalogs_validate_prefixes()
    {
        ErrorCatalog.EnsureValid([new OrchestrationErrors()]);
        Assert.Throws<InvalidOperationException>(() => ErrorCatalog.EnsureValid([new WrongPrefixCatalog()]));
    }

    private sealed class WrongPrefixCatalog : IErrorCatalog
    {
        public string Prefix => "orchestration";

        public IReadOnlyCollection<Error> Errors { get; } = [Error.Validation("sources.wrong", "Wrong module.")];
    }

    private sealed class RecordingHandler<T>(string name, List<string> calls) : IDomainEventHandler<T>
        where T : IDomainEvent
    {
        public Task HandleAsync(T domainEvent, CancellationToken cancellationToken)
        {
            calls.Add(name);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int Commits { get; private set; }

        public int Rollbacks { get; private set; }

        public bool HasCommitted => Commits > 0;

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            Commits++;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            Rollbacks++;
            return Task.CompletedTask;
        }
    }

    private sealed class MapServiceProvider : Dictionary<Type, object>, IServiceProvider
    {
        public object? GetService(Type serviceType) => TryGetValue(serviceType, out var service) ? service : null;
    }
}
