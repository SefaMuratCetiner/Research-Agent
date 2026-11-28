using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Provenance.Application.Common;

namespace Provenance.Adapters;

public static class AdaptersModule
{
    public static Assembly MigrationsAssembly => typeof(AdaptersModule).Assembly;

    public static IServiceCollection AddProvenanceAdapters(this IServiceCollection services) =>
        services.AddScoped<ILedger, PostgresLedger>();
}
