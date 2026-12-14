using Npgsql;
using Xunit;

namespace PaulaSouza.ConcurrencyTests;

public sealed class ConcurrencyGuardTests
{
    [Fact]
    public async Task ConcurrentDuplicateLeadIdsAreRejectedByTheDatabase()
    {
        var connectionString = Environment.GetEnvironmentVariable("PAULASOUZA_HOMOLOG_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("PAULASOUZA_HOMOLOG_CONNECTION is required for concurrency tests.");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.Equal(5434, builder.Port);
        Assert.Equal("paula_souza_homologacao", builder.Database);
        await using (var identityConnection = new NpgsqlConnection(builder.ConnectionString))
        {
            await identityConnection.OpenAsync();
            await using var identity = new NpgsqlCommand("SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port()", identityConnection);
            await using var reader = await identity.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("paula_souza_homologacao", reader.GetString(0));
            Assert.Equal("paula_app_homolog", reader.GetString(1));
            Assert.Equal("127.0.0.1", reader.GetString(2));
            Assert.Equal(5434, reader.GetInt32(3));
        }
        var id = Guid.NewGuid();

        async Task InsertAsync()
        {
            await using var connection = new NpgsqlConnection(builder.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("INSERT INTO leads(id,name,phone,source,status,created_at_utc,updated_at_utc,revision) VALUES (@id,@name,@phone,'test','Novo',CURRENT_TIMESTAMP,CURRENT_TIMESTAMP,0)", connection);
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("name", "__synthetic_concurrency__");
            command.Parameters.AddWithValue("phone", "000000000");
            await command.ExecuteNonQueryAsync();
        }

        var results = await Task.WhenAll(
            Task.Run(async () => { try { await InsertAsync(); return "ok"; } catch (PostgresException ex) when (ex.SqlState == "23505") { return "duplicate"; } }),
            Task.Run(async () => { try { await InsertAsync(); return "ok"; } catch (PostgresException ex) when (ex.SqlState == "23505") { return "duplicate"; } }));

        Assert.Equal(1, results.Count(x => x == "ok"));
        Assert.Equal(1, results.Count(x => x == "duplicate"));

        await using var cleanup = new NpgsqlConnection(builder.ConnectionString);
        await cleanup.OpenAsync();
        await using var delete = new NpgsqlCommand("DELETE FROM leads WHERE id=@id", cleanup);
        delete.Parameters.AddWithValue("id", id);
        Assert.Equal(1, await delete.ExecuteNonQueryAsync());
    }
}
