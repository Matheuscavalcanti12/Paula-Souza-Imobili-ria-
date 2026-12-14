using Npgsql;

namespace PaulaSouza.Services;

public static class PostgresDataSourceFactory
{
    public static NpgsqlDataSource Create(IConfiguration configuration)
    {
        var raw = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("ConnectionStrings:Default não foi configurada.");

        var connection = new NpgsqlConnectionStringBuilder(raw)
        {
            MinPoolSize = Math.Max(0, configuration.GetValue("Database:MinimumPoolSize", 0)),
            MaxPoolSize = Math.Max(1, configuration.GetValue("Database:MaximumPoolSize", 20)),
            Timeout = Math.Max(1, configuration.GetValue("Database:ConnectionTimeoutSeconds", 5)),
            CommandTimeout = Math.Max(1, configuration.GetValue("Database:CommandTimeoutSeconds", 15))
        };

        return NpgsqlDataSource.Create(connection.ConnectionString);
    }
}
