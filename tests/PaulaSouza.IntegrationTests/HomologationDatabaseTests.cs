using Microsoft.Extensions.Configuration;
using Npgsql;
using PaulaSouza.Data;
using PaulaSouza.Services;
using Xunit;

namespace PaulaSouza.IntegrationTests;

public sealed class HomologationDatabaseTests
{
    [Fact]
    public async Task SchemaAndDataAreOnTheIsolatedEndpoint()
    {
        var connection = Environment.GetEnvironmentVariable("PAULASOUZA_HOMOLOG_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("PAULASOUZA_HOMOLOG_CONNECTION is required for integration tests.");

        var builder = new NpgsqlConnectionStringBuilder(connection);
        Assert.Equal("paula_souza_homologacao", builder.Database);
        Assert.Equal(5434, builder.Port);
        await using var db = new NpgsqlConnection(builder.ConnectionString);
        await db.OpenAsync();
        await using (var identity = new NpgsqlCommand("SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port()", db))
        await using (var reader = await identity.ExecuteReaderAsync())
        {
            Assert.True(await reader.ReadAsync());
            Assert.Equal("paula_souza_homologacao", reader.GetString(0));
            Assert.Equal("paula_app_homolog", reader.GetString(1));
            Assert.Equal("127.0.0.1", reader.GetString(2));
            Assert.Equal(5434, reader.GetInt32(3));
        }
        await using var command = new NpgsqlCommand("SELECT count(*) FROM schema_migrations WHERE version='002_operational_persistence'", db);
        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task PublicCatalogFiltersPaginationAndPhotoOrderingUsePostgres()
    {
        await using var dataSource = await OpenDataSourceAsync();
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var sampleCommand = new NpgsqlCommand("""
            SELECT p.code, p.purpose, p.type, p.city, p.district, p.price, p.bedrooms
            FROM properties p
            WHERE p.status = 'Publicado'
            ORDER BY p.featured DESC, p.updated_at_utc DESC, p.id
            LIMIT 1
            """, connection);
        await using var sampleReader = await sampleCommand.ExecuteReaderAsync();
        Assert.True(await sampleReader.ReadAsync(), "A homologação precisa conter um imóvel publicado para validar o catálogo.");
        var code = sampleReader.GetString(0);
        var purpose = sampleReader.GetString(1);
        var type = sampleReader.GetString(2);
        var city = sampleReader.GetString(3);
        var district = sampleReader.GetString(4);
        var price = sampleReader.GetDecimal(5);
        var bedrooms = sampleReader.GetInt32(6);
        await sampleReader.DisposeAsync();

        var service = new PropertyDatabaseService(CreateConfiguration(dataSource.ConnectionString), dataSource);
        var result = await service.SearchPublicAsync(new PropertyQuery(purpose.ToUpperInvariant(), type.ToUpperInvariant(), city.ToUpperInvariant(), district.ToUpperInvariant(), code.ToLowerInvariant(), price, price, bedrooms, Page: 1, PageSize: 1), CancellationToken.None);

        Assert.Equal(1, result.Page);
        Assert.Equal(1, result.PageSize);
        Assert.True(result.Total >= 1);
        var item = Assert.Single(result.Items);
        Assert.Equal(code, item.Code);
        Assert.Equal(city, item.City);
        Assert.Equal(district, item.District);
        Assert.DoesNotContain(item.GetType().GetProperties(), property => property.Name is "OwnerName" or "OwnerPhone" or "OwnerEmail" or "ExactAddress" or "Status");

        await using var photoConnection = await dataSource.OpenConnectionAsync();
        await using var photoCommand = new NpgsqlCommand("""
            SELECT pp.storage_key
            FROM property_photos pp
            INNER JOIN properties p ON p.id = pp.property_id
            WHERE p.code = @code
            ORDER BY pp.sort_order, pp.id
            """, photoConnection);
        photoCommand.Parameters.AddWithValue("code", code);
        var expectedPhotos = new List<string>();
        await using var photoReader = await photoCommand.ExecuteReaderAsync();
        while (await photoReader.ReadAsync()) expectedPhotos.Add(photoReader.GetString(0));
        Assert.Equal(expectedPhotos, item.Photos);
    }

    [Fact]
    public async Task PublicDetailsRejectUnpublishedPropertiesAndHonorCancellation()
    {
        await using var dataSource = await OpenDataSourceAsync();
        var service = new PropertyDatabaseService(CreateConfiguration(dataSource.ConnectionString), dataSource);
        await using var connection = await dataSource.OpenConnectionAsync();

        await using var unpublishedCommand = new NpgsqlCommand("SELECT code FROM properties WHERE status <> 'Publicado' ORDER BY id LIMIT 1", connection);
        var unpublishedCode = await unpublishedCommand.ExecuteScalarAsync() as string;
        if (!string.IsNullOrWhiteSpace(unpublishedCode))
            Assert.Null(await service.GetPublicAsync(unpublishedCode, CancellationToken.None));

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.SearchPublicAsync(new PropertyQuery(null, null, null, null, null, null, null, null, Page: 1, PageSize: 1), cancelled.Token));
    }

    private static IConfiguration CreateConfiguration(string connectionString)
        => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString
        }).Build();

    private static async Task<NpgsqlDataSource> OpenDataSourceAsync()
    {
        var raw = Environment.GetEnvironmentVariable("PAULASOUZA_HOMOLOG_CONNECTION");
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("PAULASOUZA_HOMOLOG_CONNECTION is required for catalog integration tests.");

        var builder = new NpgsqlConnectionStringBuilder(raw);
        Assert.Equal("paula_souza_homologacao", builder.Database);
        Assert.Equal(5434, builder.Port);
        var dataSource = NpgsqlDataSource.Create(builder.ConnectionString);
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var identity = new NpgsqlCommand("SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port(), rolsuper FROM pg_roles WHERE rolname = current_user", connection);
        await using var reader = await identity.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("paula_souza_homologacao", reader.GetString(0));
        Assert.Equal("paula_app_homolog", reader.GetString(1));
        Assert.Equal("127.0.0.1", reader.GetString(2));
        Assert.Equal(5434, reader.GetInt32(3));
        Assert.False(reader.GetBoolean(4));
        return dataSource;
    }
}
