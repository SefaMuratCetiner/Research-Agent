using System.Reflection;

namespace Orchestration.Adapters;

/// <summary>Marks the adapter ring for the host, which binds the application ports to these adapters.</summary>
public static class AdaptersModule
{
    public static Assembly MigrationsAssembly => typeof(AdaptersModule).Assembly;
}
