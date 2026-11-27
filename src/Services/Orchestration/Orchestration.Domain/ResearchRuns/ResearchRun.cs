using Orchestration.Domain.Shared;
using ResearchAgent.SharedKernel;

namespace Orchestration.Domain.ResearchRuns;

/// <summary>
/// The research run: a state machine that decides every next step, reserves each step's budget before it is
/// dispatched, and settles it when the result arrives. It never calls a model; workers do that.
/// <para>Accepted → Planning → Researching → Verifying → Synthesizing → Checking → Completed, or Failed, Cancelled,
/// BudgetExhausted.</para>
/// </summary>
public sealed class ResearchRun : AggregateRoot<Guid>
{
    public const int MaxQuestionLength = 2000;

    private readonly List<RunStep> _steps;
    private readonly List<Finding> _findings;
    private List<SubQuestion> _plan;

    private ResearchRun(Guid id, int version, string question, Money budget, string? idempotencyKey, RunStatus status,
        DateTimeOffset createdAt, DateTimeOffset updatedAt, DateTimeOffset? completedAt, string? failureCode,
        string? reportJson, List<SubQuestion> plan, List<RunStep> steps, List<Finding> findings)
        : base(id, version)
    {
        Question = question;
        Budget = budget;
        IdempotencyKey = idempotencyKey;
        Status = status;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        CompletedAt = completedAt;
        FailureCode = failureCode;
        ReportJson = reportJson;
        _plan = plan;
        _steps = steps;
        _findings = findings;
    }

    public string Question { get; }
    public Money Budget { get; }
    public string? IdempotencyKey { get; }
    public RunStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? FailureCode { get; private set; }

    /// <summary>The structured JSON report. Orchestration stores it without interpreting it.</summary>
    public string? ReportJson { get; private set; }

    public IReadOnlyList<SubQuestion> Plan => _plan;
    public IReadOnlyList<RunStep> Steps => _steps;
    public IReadOnlyList<Finding> Findings => _findings;

    public Money Charged => _steps.Aggregate(Money.Zero, (sum, s) => sum + s.Charged);
    public Money Reserved => _steps.Aggregate(Money.Zero, (sum, s) => sum + s.OpenReservation);
    public Money Available => Budget - Charged - Reserved;
    public IEnumerable<Finding> CitableFindings => _findings.Where(f => f.IsCitable);

    public static Result<ResearchRun> Create(Guid id, string question, Money budget, Money maximumBudget,
        string? idempotencyKey, DateTimeOffset now)
    {
        var trimmed = question?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return OrchestrationErrors.QuestionRequired;
        }

        if (trimmed.Length > MaxQuestionLength)
        {
            return OrchestrationErrors.QuestionTooLong;
        }

        if (!budget.IsPositive || budget > maximumBudget)
        {
            return OrchestrationErrors.BudgetOutOfRange;
        }

        return new ResearchRun(id, 0, trimmed, budget, idempotencyKey, RunStatus.Accepted, now, now, null, null, null,
            [], [], []);
    }

    public static ResearchRun Rehydrate(Guid id, int version, string question, Money budget, string? idempotencyKey,
        RunStatus status, DateTimeOffset createdAt, DateTimeOffset updatedAt, DateTimeOffset? completedAt,
        string? failureCode, string? reportJson, IEnumerable<SubQuestion> plan, IEnumerable<RunStep> steps,
        IEnumerable<Finding> findings) =>
        new(id, version, question, budget, idempotencyKey, status, createdAt, updatedAt, completedAt, failureCode,
            reportJson, plan.ToList(), steps.ToList(), findings.ToList());

    // ---------------- Deciding the next steps ----------------

    /// <summary>
    /// Moves the run forward from its current state and returns the steps to dispatch now (possibly none). Call it
    /// after creating the run and after recording each result.
    /// </summary>
    public IReadOnlyList<RunStep> Advance(Func<Guid> newId, DateTimeOffset now, RunPolicies policies)
    {
        if (Status.IsTerminal() || _steps.Any(s => s.IsOpen))
        {
            return [];
        }

        return Status switch
        {
            RunStatus.Accepted => DispatchSingle(StepRole.Planner, RunStatus.Planning, newId(), now, policies,
                Money.Max(Budget * policies.Budget.PlannerShare, policies.Budget.MinimumStepBudget)),
            RunStatus.Planning => AfterPlanning(newId, now, policies),
            RunStatus.Researching => StartVerification(newId(), now, policies),
            RunStatus.Verifying => StartSynthesis(newId(), now, policies),
            RunStatus.Synthesizing => DispatchSingle(StepRole.ReportChecker, RunStatus.Checking, newId(), now, policies, Available),
            RunStatus.Checking => Finish(RunStatus.Completed, null, now),
            _ => [],
        };
    }

    private IReadOnlyList<RunStep> AfterPlanning(Func<Guid> newId, DateTimeOffset now, RunPolicies policies)
    {
        if (_plan.Count == 0)
        {
            // A plan may be empty when past findings already answer the question.
            return _findings.Count > 0
                ? StartVerification(newId(), now, policies)
                : Finish(RunStatus.Failed, OrchestrationErrors.NoPlan.Code, now);
        }

        var holdBack = policies.Budget.HoldBack(Budget, StepRole.Verifier, StepRole.Synthesizer, StepRole.ReportChecker);
        var pool = Available - holdBack;
        var count = Math.Min(_plan.Count, policies.Budget.MaxSubQuestions);
        while (count > 0 && pool / count < policies.Budget.MinimumStepBudget)
        {
            count--;
        }

        if (count == 0)
        {
            return _findings.Count > 0
                ? StartVerification(newId(), now, policies)
                : Finish(RunStatus.BudgetExhausted, OrchestrationErrors.BudgetExhausted.Code, now);
        }

        var slice = pool / count;
        var pickup = policies.Lease.Pickup;
        var dispatched = _plan.Take(count)
            .Select(q => RunStep.Dispatch(newId(), StepRole.SubResearcher, slice, now, pickup, q.Text, q.Queries))
            .ToList();
        foreach (var step in dispatched)
        {
            AddStep(step);
        }

        ChangeStatus(RunStatus.Researching, now);
        return dispatched;
    }

    private IReadOnlyList<RunStep> StartVerification(Guid stepId, DateTimeOffset now, RunPolicies policies)
    {
        if (_findings.Count == 0)
        {
            return Finish(RunStatus.Failed, OrchestrationErrors.NoFindings.Code, now);
        }

        var amount = Available - policies.Budget.HoldBack(Budget, StepRole.Synthesizer, StepRole.ReportChecker);
        return DispatchSingle(StepRole.Verifier, RunStatus.Verifying, stepId, now, policies, amount);
    }

    private IReadOnlyList<RunStep> StartSynthesis(Guid stepId, DateTimeOffset now, RunPolicies policies)
    {
        if (!CitableFindings.Any())
        {
            return Finish(RunStatus.Failed, OrchestrationErrors.NoVerifiedFindings.Code, now);
        }

        var amount = Available - policies.Budget.HoldBack(Budget, StepRole.ReportChecker);
        return DispatchSingle(StepRole.Synthesizer, RunStatus.Synthesizing, stepId, now, policies, amount);
    }

    private IReadOnlyList<RunStep> DispatchSingle(StepRole role, RunStatus next, Guid stepId, DateTimeOffset now,
        RunPolicies policies, Money amount)
    {
        amount = Money.Min(amount, Available);
        if (amount < policies.Budget.MinimumStepBudget)
        {
            return Finish(RunStatus.BudgetExhausted, OrchestrationErrors.BudgetExhausted.Code, now);
        }

        var step = RunStep.Dispatch(stepId, role, amount, now, policies.Lease.Pickup);
        AddStep(step);
        ChangeStatus(next, now);
        return [step];
    }

    // ---------------- Recording results ----------------

    public Result RecordPlan(Guid stepId, int attempt, IReadOnlyList<SubQuestion> plan, IReadOnlyList<Finding> reusedFindings,
        Money cost, DateTimeOffset now, RunPolicies policies)
    {
        var step = OpenStep(stepId, attempt, StepRole.Planner);
        if (step.IsFailure)
        {
            return step.Error;
        }

        _plan = plan
            .Where(q => !string.IsNullOrWhiteSpace(q.Text))
            .Take(policies.Budget.MaxSubQuestions)
            .ToList();
        foreach (var finding in reusedFindings.Where(f => _findings.All(x => x.Id != f.Id)))
        {
            _findings.Add(finding);
        }

        Settle(step.Value, cost, failed: null, now);
        return Result.Success();
    }

    public Result RecordSubResearch(Guid stepId, int attempt, IReadOnlyList<Finding> findings, Money cost, DateTimeOffset now)
    {
        var step = OpenStep(stepId, attempt, StepRole.SubResearcher);
        if (step.IsFailure)
        {
            return step.Error;
        }

        foreach (var finding in findings.Where(f => _findings.All(x => x.Id != f.Id)))
        {
            _findings.Add(finding);
        }

        Settle(step.Value, cost, failed: null, now);
        return Result.Success();
    }

    public Result RecordVerification(Guid stepId, int attempt, IReadOnlyDictionary<Guid, FindingVerification> verifications,
        Money cost, DateTimeOffset now)
    {
        var step = OpenStep(stepId, attempt, StepRole.Verifier);
        if (step.IsFailure)
        {
            return step.Error;
        }

        foreach (var finding in _findings)
        {
            // A finding the verifier did not return stays unverified, which means it cannot be cited.
            if (verifications.TryGetValue(finding.Id, out var verification))
            {
                finding.Verify(verification);
            }
        }

        Settle(step.Value, cost, failed: null, now);
        return Result.Success();
    }

    public Result RecordReport(Guid stepId, int attempt, string reportJson, Money cost, DateTimeOffset now) =>
        RecordReportFrom(StepRole.Synthesizer, stepId, attempt, reportJson, cost, now);

    public Result RecordCheckedReport(Guid stepId, int attempt, string reportJson, Money cost, DateTimeOffset now) =>
        RecordReportFrom(StepRole.ReportChecker, stepId, attempt, reportJson, cost, now);

    private Result RecordReportFrom(StepRole role, Guid stepId, int attempt, string reportJson, Money cost, DateTimeOffset now)
    {
        var step = OpenStep(stepId, attempt, role);
        if (step.IsFailure)
        {
            return step.Error;
        }

        ReportJson = reportJson;
        Settle(step.Value, cost, failed: null, now);
        return Result.Success();
    }

    /// <summary>
    /// Records a step that failed for good. A failed sub-researcher only removes its findings from the run; any other
    /// failed role ends the run.
    /// </summary>
    public Result RecordStepFailure(Guid stepId, int attempt, string errorCode, Money cost, DateTimeOffset now)
    {
        var step = OpenStep(stepId, attempt, role: null);
        if (step.IsFailure)
        {
            return step.Error;
        }

        Settle(step.Value, cost, errorCode, now);
        if (step.Value.Role != StepRole.SubResearcher)
        {
            Finish(RunStatus.Failed, errorCode, now);
        }

        return Result.Success();
    }

    // ---------------- Leases and cancellation ----------------

    /// <summary>
    /// Finds open steps whose lease has passed. Each gets another attempt with a fresh lease and is returned for
    /// re-dispatch; a step out of attempts fails with <see cref="OrchestrationErrors.LeaseExpired"/> and is charged its
    /// full reservation. Every attempt of a step shares one budget in Agent Execution, so a redispatch reserves nothing
    /// new: the step can never spend more than <see cref="RunStep.Reserved"/>, however many attempts run.
    /// </summary>
    public IReadOnlyList<RunStep> RenewExpiredLeases(DateTimeOffset now, RunPolicies policies)
    {
        if (Status.IsTerminal())
        {
            return [];
        }

        var redispatch = new List<RunStep>();
        foreach (var step in _steps.Where(s => s.IsOpen && s.LeaseUntil <= now).ToList())
        {
            if (step.Attempt < policies.Lease.MaxAttempts)
            {
                step.Redispatch(now, policies.Lease.Pickup);
                Raise(new StepDispatched(Id, step));
                redispatch.Add(step);
            }
            else
            {
                // An attempt may still be running and can spend up to the step's cap, so the whole reservation is
                // charged rather than freed for later steps.
                RecordStepFailure(step.Id, step.Attempt, OrchestrationErrors.LeaseExpired.Code, step.Reserved, now);
            }
        }

        if (redispatch.Count > 0)
        {
            UpdatedAt = now;
        }

        return redispatch;
    }

    /// <summary>
    /// A worker started an attempt: the step's lease now runs for its role from <paramref name="now"/>, instead of the
    /// pickup allowance that covered the wait in the queue. A notice from an older attempt, or for a settled step, is
    /// stale and changes nothing.
    /// </summary>
    public Result MarkStepStarted(Guid stepId, int attempt, DateTimeOffset now, RunPolicies policies)
    {
        var open = OpenStep(stepId, attempt, role: null);
        if (open.IsFailure)
        {
            return open.Error;
        }

        var step = open.Value;
        if (attempt != step.Attempt)
        {
            return OrchestrationErrors.StaleStepResult;
        }

        step.Start(now, policies.Lease.For(step.Role));
        UpdatedAt = now;
        return Result.Success();
    }

    public Result Cancel(DateTimeOffset now)
    {
        if (Status.IsTerminal())
        {
            return OrchestrationErrors.RunFinished;
        }

        foreach (var step in _steps.Where(s => s.IsOpen))
        {
            Settle(step, Money.Zero, "orchestration.cancelled", now);
        }

        Finish(RunStatus.Cancelled, null, now);
        return Result.Success();
    }

    // ---------------- Helpers ----------------

    private Result<RunStep> OpenStep(Guid stepId, int attempt, StepRole? role)
    {
        if (Status.IsTerminal())
        {
            return OrchestrationErrors.RunFinished;
        }

        var step = _steps.FirstOrDefault(s => s.Id == stepId);
        if (step is null)
        {
            return OrchestrationErrors.UnknownStep;
        }

        if (role is { } expected && step.Role != expected)
        {
            return OrchestrationErrors.WrongRole;
        }

        // A result from an older attempt is accepted while the step is still open: the work is the same and the
        // worker reuses stored model responses, so the first result to arrive wins.
        if (!step.IsOpen || attempt > step.Attempt)
        {
            return OrchestrationErrors.StaleStepResult;
        }

        return step;
    }

    private void Settle(RunStep step, Money cost, string? failed, DateTimeOffset now)
    {
        if (failed is null)
        {
            step.Complete(cost, now);
        }
        else
        {
            step.Fail(cost, failed, now);
        }

        UpdatedAt = now;
        Raise(new StepSettled(Id, step.Id, step.Role, step.Status, step.Charged, Charged));
    }

    private void AddStep(RunStep step)
    {
        _steps.Add(step);
        Raise(new StepDispatched(Id, step));
    }

    private void ChangeStatus(RunStatus next, DateTimeOffset now)
    {
        if (next == Status)
        {
            return;
        }

        var previous = Status;
        Status = next;
        UpdatedAt = now;
        Raise(new RunStatusChanged(Id, previous, next, FailureCode));
    }

    private IReadOnlyList<RunStep> Finish(RunStatus terminal, string? failureCode, DateTimeOffset now)
    {
        if (Status.IsTerminal())
        {
            return [];
        }

        FailureCode = failureCode;
        CompletedAt = now;
        ChangeStatus(terminal, now);
        Raise(new RunFinished(this));
        return [];
    }
}
