using System.Reflection;
using Dapper;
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
}
