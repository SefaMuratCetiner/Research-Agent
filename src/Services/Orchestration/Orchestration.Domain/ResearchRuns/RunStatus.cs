namespace Orchestration.Domain.ResearchRuns;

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
