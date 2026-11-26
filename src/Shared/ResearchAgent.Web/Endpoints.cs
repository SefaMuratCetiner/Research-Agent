using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ResearchAgent.Web;

/// <summary>A route prefix shared by several endpoints, with the conventions they share (tags, filters, auth).</summary>
public interface IEndpointGroup
{
    string Prefix { get; }

    void Configure(RouteGroupBuilder group)
    {
    }
}

/// <summary>One endpoint (or a few tightly related ones). Found by assembly scanning, so a new file is a new route.</summary>
public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}

/// <summary>An endpoint mapped inside <typeparamref name="TGroup"/>'s route group instead of at the root.</summary>
public interface IEndpoint<TGroup> : IEndpoint
    where TGroup : IEndpointGroup;

public static class EndpointExtensions
{
    /// <summary>Registers every concrete <see cref="IEndpoint"/> and <see cref="IEndpointGroup"/> in the assembly.</summary>
    public static IServiceCollection AddEndpoints(this IServiceCollection services, Assembly assembly)
    {
        foreach (var type in assembly.DefinedTypes.Where(t => t is { IsAbstract: false, IsInterface: false }))
        {
            if (typeof(IEndpoint).IsAssignableFrom(type))
            {
                services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IEndpoint), type));
            }

            if (typeof(IEndpointGroup).IsAssignableFrom(type))
            {
                services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IEndpointGroup), type));
            }
        }

        return services;
    }

    /// <summary>Maps each group once, then each endpoint into its group, or at the root when it has none.</summary>
    public static WebApplication MapEndpoints(this WebApplication app)
    {
        var groups = app.Services.GetServices<IEndpointGroup>().ToDictionary(g => g.GetType());
        var builders = new Dictionary<Type, RouteGroupBuilder>();
        foreach (var endpoint in app.Services.GetServices<IEndpoint>())
        {
            if (GroupOf(endpoint.GetType()) is not { } groupType)
            {
                endpoint.MapEndpoint(app);
                continue;
            }

            if (!builders.TryGetValue(groupType, out var builder))
            {
                var group = groups.GetValueOrDefault(groupType)
                    ?? throw new InvalidOperationException($"Endpoint group {groupType.Name} is not registered. Call AddEndpoints for its assembly.");
                builder = app.MapGroup(group.Prefix);
                group.Configure(builder);
                builders[groupType] = builder;
            }

            endpoint.MapEndpoint(builder);
        }

        return app;
    }

    private static Type? GroupOf(Type endpointType)
    {
        var groups = endpointType.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEndpoint<>))
            .Select(i => i.GetGenericArguments()[0])
            .ToList();
        return groups.Count switch
        {
            0 => null,
            1 => groups[0],
            _ => throw new InvalidOperationException($"Endpoint {endpointType.Name} belongs to more than one group."),
        };
    }
}
