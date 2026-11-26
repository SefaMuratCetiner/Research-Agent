namespace ResearchAgent.Application.Abstractions.Tests.Fakes;

/// <summary>A service provider backed by a dictionary, so the tests need no DI container.</summary>
public sealed class MapServiceProvider : Dictionary<Type, object>, IServiceProvider
{
    public object? GetService(Type serviceType) => TryGetValue(serviceType, out var service) ? service : null;
}
