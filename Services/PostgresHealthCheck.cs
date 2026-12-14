using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace PaulaSouza.Services;

public sealed class PostgresHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var command = new NpgsqlCommand("""
                WITH required_tables(name) AS (
                    VALUES
                        ('properties'), ('property_photos'), ('leads'),
                        ('appointments'), ('owner_property_requests'),
                        ('property_alerts'), ('property_history'),
                        ('data_deletion_requests'), ('schema_migrations')
                )
                SELECT
                    NOT EXISTS (
                        SELECT 1
                        FROM required_tables t
                        WHERE NOT EXISTS (
                            SELECT 1
                            FROM information_schema.tables i
                            WHERE i.table_schema = 'public' AND i.table_name = t.name
                        )
                    )
                    AND EXISTS (
                        SELECT 1 FROM schema_migrations
                        WHERE version = '002_operational_persistence'
                    )
                    AND EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = 'public' AND table_name = 'leads'
                          AND column_name IN ('revision', 'property_code')
                        GROUP BY table_name
                        HAVING COUNT(*) = 2
                    )
                    AND EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = 'public' AND table_name = 'owner_property_requests'
                          AND column_name IN ('revision', 'form_json')
                        GROUP BY table_name
                        HAVING COUNT(*) = 2
                    )
                    AND EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = 'public' AND table_name = 'appointments'
                          AND column_name = 'revision'
                    )
                """, connection)
            {
                CommandTimeout = 3
            };
            var compatible = Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
            return compatible
                ? HealthCheckResult.Healthy("PostgreSQL disponível e schema compatível.")
                : HealthCheckResult.Unhealthy("Schema PostgreSQL incompatível ou incompleto.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Verificação cancelada.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL indisponível.", ex);
        }
    }
}
