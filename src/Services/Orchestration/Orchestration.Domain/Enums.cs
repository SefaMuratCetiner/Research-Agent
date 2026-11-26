namespace Orchestration.Domain;

public enum RunStatus
{
    Accepted,
    Planning,
    Researching,
    Verifying,
    Synthesizing,
    Checking,
    Completed,
    Failed,
    Cancelled,
    BudgetExhausted,
}

public enum StepRole
{
    Planner,
    SubResearcher,
    Verifier,
    Synthesizer,
    ReportChecker,
}

public enum StepStatus
{
    Dispatched,
    Completed,
    Failed,
}

public enum Support
{
    Supported,
    Partial,
    Unsupported,
}

public static class RunStatusExtensions
{
    public static bool IsTerminal(this RunStatus status) =>
        status is RunStatus.Completed or RunStatus.Failed or RunStatus.Cancelled or RunStatus.BudgetExhausted;
}
