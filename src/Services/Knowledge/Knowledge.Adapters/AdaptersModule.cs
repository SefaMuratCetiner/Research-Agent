using System.Reflection;
using Dapper;
using Knowledge.Application.Shared;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pgvector.Dapper;

namespace Knowledge.Adapters;

public static class AdaptersModule
{
    public static Assembly MigrationsAssembly => typeof(AdaptersModule).Assembly;

    /// <summary>pgvector support for the data source and for Dapper parameters.</summary>
    public static void ConfigureDataSource(NpgsqlDataSourceBuilder builder)
    {
        builder.UseVector();
        SqlMapper.AddTypeHandler(new VectorTypeHandler());
    }

    public static IServiceCollection AddKnowledgeAdapters(this IServiceCollection services)
    {
        services.AddScoped<IKnowledgeStore, KnowledgeStore>();
        return services;
    }
}
