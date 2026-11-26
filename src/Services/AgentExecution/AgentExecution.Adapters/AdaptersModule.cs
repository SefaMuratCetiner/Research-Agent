using System.Reflection;

namespace AgentExecution.Adapters;

public static class AdaptersModule
{
    public static Assembly MigrationsAssembly => typeof(AdaptersModule).Assembly;
}
