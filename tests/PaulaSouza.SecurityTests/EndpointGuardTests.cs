using Npgsql;
using Xunit;

namespace PaulaSouza.SecurityTests;

public sealed class EndpointGuardTests
{
    [Fact]
    public async Task ApplicationRoleHasNoAdministrativeAttributes()
    {
        var raw = Environment.GetEnvironmentVariable("PAULASOUZA_HOMOLOG_CONNECTION");
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("PAULASOUZA_HOMOLOG_CONNECTION is required for security tests.");

        var builder = new NpgsqlConnectionStringBuilder(raw);
        Assert.Equal(5434, builder.Port);
        Assert.Equal("paula_souza_homologacao", builder.Database);
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using (var identity = new NpgsqlCommand("SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port()", connection))
        await using (var identityReader = await identity.ExecuteReaderAsync())
        {
            Assert.True(await identityReader.ReadAsync());
            Assert.Equal("paula_souza_homologacao", identityReader.GetString(0));
            Assert.Equal("paula_app_homolog", identityReader.GetString(1));
            Assert.Equal("127.0.0.1", identityReader.GetString(2));
            Assert.Equal(5434, identityReader.GetInt32(3));
        }
        await using var command = new NpgsqlCommand("SELECT rolsuper, rolcreatedb, rolcreaterole, rolreplication, rolbypassrls FROM pg_roles WHERE rolname=current_user", connection);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        for (var index = 0; index < reader.FieldCount; index++)
            Assert.False(reader.GetBoolean(index));
    }
}
