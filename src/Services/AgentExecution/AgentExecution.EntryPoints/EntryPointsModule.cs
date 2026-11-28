using System.Reflection;

namespace AgentExecution.EntryPoints;

/// <summary>Marks the entry-point ring for the host, which registers its endpoints, consumers and jobs.</summary>
public static class EntryPointsModule
{
    public static Assembly Assembly => typeof(EntryPointsModule).Assembly;
}
