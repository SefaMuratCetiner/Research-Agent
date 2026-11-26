namespace AgentExecution.Application.Shared;

/// <summary>What a delivery of a step finds when it opens the step's budget.</summary>
public enum StepBudgetState
{
    /// <summary>The step is open; this delivery runs it.</summary>
    Open,

    /// <summary>Another attempt already reported the step's result.</summary>
    Closed,

    /// <summary>The run ended (completed, failed or cancelled).</summary>
    RunFinished,
}
