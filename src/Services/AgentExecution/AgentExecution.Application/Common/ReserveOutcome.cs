namespace AgentExecution.Application.Common;

/// <summary>The result of reserving against a step's shared budget.</summary>
public enum ReserveOutcome
{
    Reserved,

    /// <summary>The reservation would pass the step's cap.</summary>
    OverCap,

    /// <summary>The step was closed by another attempt, or its run finished.</summary>
    Stopped,
}
