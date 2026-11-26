using Orchestration.Application.Abstractions;
using Orchestration.Application.Runs;
using Orchestration.Domain;
using ResearchAgent.Application.Abstractions;
using ResearchAgent.Contracts;
using ResearchAgent.SharedKernel;

namespace Orchestration.Application.Features.RecordStepCompleted;

/// <summary>Records a worker's result, charges its cost, and dispatches whatever the run needs next.</summary>
public sealed record RecordStepCompletedCommand(AgentStepCompletedV1 Result) : IRequest<Result>, ITransactionalRequest;

public sealed class RecordStepCompletedHandler(
    IResearchRunRepository runs,
    RunProgression progression,
    IClock clock,
    RunPolicies policies) : IRequestHandler<RecordStepCompletedCommand, Result>
{
    public async Task<Result> Handle(RecordStepCompletedCommand request, CancellationToken cancellationToken)
    {
        var message = request.Result;
        var run = await runs.GetAsync(message.RunId, cancellationToken);
        if (run is null)
        {
            return OrchestrationErrors.RunNotFound;
        }

        var now = clock.UtcNow;
        var cost = ContractMapping.Cost(message.Usage);
        var output = message.Output;
        var recorded = message.Role switch
        {
            AgentRoles.Planner when output.Plan is { } plan => run.RecordPlan(
                message.StepId, message.Attempt,
                plan.SubQuestions.Select(q => new SubQuestion(q.SubQuestion, q.Queries)).ToList(),
                plan.ReusedFindings.Select(f => f.ToDomain(message.StepId)).ToList(),
                cost, now, policies),
            AgentRoles.SubResearcher when output.Findings is { } findings => run.RecordSubResearch(
                message.StepId, message.Attempt, findings.Select(f => f.ToDomain(message.StepId)).ToList(), cost, now),
            AgentRoles.Verifier when output.Verifications is { } verifications => run.RecordVerification(
                message.StepId, message.Attempt,
                verifications.ToDictionary(
                    v => v.FindingId,
                    v => new FindingVerification(v.QuoteMatched, ContractMapping.ToSupport(v.Support), v.JudgeProvider)),
                cost, now),
            AgentRoles.Synthesizer when output.Report is { } report => run.RecordReport(
                message.StepId, message.Attempt, ContractMapping.Serialize(report), cost, now),
            AgentRoles.ReportChecker when output.Report is { } report => run.RecordCheckedReport(
                message.StepId, message.Attempt, ContractMapping.Serialize(report), cost, now),
            _ => OrchestrationErrors.WrongRole,
        };

        return recorded.IsFailure ? recorded : await progression.AdvanceAndSaveAsync(run, [], cancellationToken);
    }
}
