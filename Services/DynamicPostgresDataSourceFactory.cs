using Npgsql;

namespace PaulaSouza.Services;

public static class DynamicPostgresDataSourceFactory
{
    public static NpgsqlDataSource Create(IConfiguration configuration)
    {
        var raw = configuration.GetConnectionString("Default");
        var hasRaw = !string.IsNullOrWhiteSpace(raw);
        var connection = hasRaw
            ? new NpgsqlConnectionStringBuilder(raw)
            : new NpgsqlConnectionStringBuilder();

        Apply(configuration, connection, hasRaw, "Host", configuration["Database:Host"]);
        Apply(configuration, connection, hasRaw, "Port", ParsePort(configuration["Database:Port"]));
        Apply(configuration, connection, hasRaw, "Database", configuration["Database:Name"]);
        Apply(configuration, connection, hasRaw, "Username", configuration["Database:Username"]);
        Apply(configuration, connection, hasRaw, "Password", configuration["Database:Password"]);
        if (Enum.TryParse<Npgsql.SslMode>(configuration["Database:SslMode"], true, out var sslMode))
        {
            if (hasRaw && connection.SslMode != sslMode)
                throw new InvalidOperationException("Database:SslMode conflita com ConnectionStrings:Default.");
            connection.SslMode = sslMode;
        }

        if (string.IsNullOrWhiteSpace(connection.Host) ||
            connection.Port <= 0 ||
            string.IsNullOrWhiteSpace(connection.Database) ||
            string.IsNullOrWhiteSpace(connection.Username))
            throw new InvalidOperationException(
                "Configure uma conexão PostgreSQL completa por ConnectionStrings:Default ou Database__Host/Port/Name/Username.");

        connection.MinPoolSize = Math.Max(0, configuration.GetValue("Database:MinimumPoolSize", 0));
        connection.MaxPoolSize = Math.Max(1, configuration.GetValue("Database:MaximumPoolSize", 20));
        connection.Timeout = Math.Max(1, configuration.GetValue("Database:ConnectionTimeoutSeconds", 5));
        connection.CommandTimeout = Math.Max(1, configuration.GetValue("Database:CommandTimeoutSeconds", 15));
        if (connection.MaxPoolSize < connection.MinPoolSize)
            throw new InvalidOperationException("Database:MaximumPoolSize não pode ser menor que Database:MinimumPoolSize.");

        return NpgsqlDataSource.Create(connection.ConnectionString);
    }

    private static int? ParsePort(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return int.TryParse(value, out var port) && port is > 0 and <= 65535
            ? port
            : throw new InvalidOperationException("Database:Port deve estar entre 1 e 65535.");
    }

    private static void Apply<T>(
        IConfiguration configuration,
        NpgsqlConnectionStringBuilder connection,
        bool hasRaw,
        string key,
        T? value) where T : struct
    {
        if (!value.HasValue) return;
        var current = connection[key];
        if (hasRaw && current is not null &&
            !string.Equals(Convert.ToString(current), Convert.ToString(value.Value), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Database:{key.Replace(" ", string.Empty)} conflita com ConnectionStrings:Default.");
        connection[key] = value.Value;
    }

    private static void Apply(
        IConfiguration configuration,
        NpgsqlConnectionStringBuilder connection,
        bool hasRaw,
        string key,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var current = connection[key];
        if (hasRaw && current is not null &&
            !string.Equals(Convert.ToString(current), value, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Database:{key.Replace(" ", string.Empty)} conflita com ConnectionStrings:Default.");
        connection[key] = value;
    }
}
