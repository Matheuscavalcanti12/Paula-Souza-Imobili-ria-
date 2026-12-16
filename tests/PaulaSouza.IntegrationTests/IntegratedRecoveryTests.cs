using Amazon.S3;
using Amazon.S3.Model;
using Npgsql;
using System.Security.Cryptography;
using Xunit;

namespace PaulaSouza.IntegrationTests;

public sealed class IntegratedRecoveryTests
{
    private sealed class RecoveryFactAttribute : FactAttribute
    {
        public RecoveryFactAttribute()
        {
            if (!string.Equals(Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_ENABLED"), "true", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_CONNECTION")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_DATABASE")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_USER")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_ACCESS_KEY")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_SECRET_KEY")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_S3_ENDPOINT")) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_S3_BUCKET")))
                Skip = "Requires explicit recovery enablement, isolated database identity and local synthetic S3 credentials.";
        }
    }

    [RecoveryFact]
    public async Task RestoredDatabaseMatchesSyntheticS3ObjectByKeyAndSha256()
    {
        var connectionString = Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_CONNECTION")!;
        var endpoint = Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_S3_ENDPOINT")!;
        var bucket = Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_S3_BUCKET")!;
        var expectedDatabase = Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_DATABASE")!;
        var expectedUser = Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_USER")!;
        var expectedPort = int.TryParse(Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_PORT"), out var configuredPort)
            ? configuredPort
            : 5434;
        var expectedKeyPrefix = Environment.GetEnvironmentVariable("PAULASOUZA_RECOVERY_KEY_PREFIX") ?? "recovery/";

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.True(builder.Host is "127.0.0.1" or "localhost" or "::1", "Recovery DB must be loopback-only.");
        Assert.Equal(expectedPort, builder.Port);
        Assert.Equal(expectedDatabase, builder.Database);
        Assert.Equal(expectedUser, builder.Username);
        var endpointUri = new Uri(endpoint, UriKind.Absolute);
        Assert.True(endpointUri.Host is "127.0.0.1" or "localhost" or "::1", "Recovery S3 endpoint must be loopback-only.");
        Assert.StartsWith("ps-recovery-", bucket, StringComparison.Ordinal);
        var code = $"REC-{Guid.NewGuid():N}"[..16];
        var key = $"{expectedKeyPrefix.TrimEnd('/')}/{code}.jpg";
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(code + ":synthetic-photo"));
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var client = new AmazonS3Client(
            Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_ACCESS_KEY"),
            Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_SECRET_KEY"),
            new AmazonS3Config { ServiceURL = endpoint, AuthenticationRegion = "us-east-1", ForcePathStyle = true });

        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync();
        var identityValidated = false;
        var fixtureCreated = false;
        try
        {
            await using (var identity = new NpgsqlCommand("""
                SELECT current_database(), current_user, host(inet_server_addr()), inet_server_port(), r.rolsuper
                FROM pg_roles r WHERE r.rolname = current_user;
                """, db))
            await using (var identityRow = await identity.ExecuteReaderAsync())
            {
                Assert.True(await identityRow.ReadAsync(), "Recovery identity query returned no row.");
                Assert.Equal(expectedDatabase, identityRow.GetString(0));
                Assert.Equal(expectedUser, identityRow.GetString(1));
                Assert.Equal("127.0.0.1", identityRow.GetString(2));
                Assert.Equal(expectedPort, identityRow.GetInt32(3));
                Assert.False(identityRow.GetBoolean(4), "The recovery application role must not be superuser.");
                identityValidated = true;
            }

            await client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = bucket,
                Key = key,
                InputStream = new MemoryStream(bytes),
                ContentType = "image/jpeg"
            });

            await using var insert = new NpgsqlCommand("""
                INSERT INTO properties
                    (id,code,title,purpose,type,city,district,status,featured,metadata_json,owner_email)
                VALUES
                    (gen_random_uuid(),@code,'Recovery fixture','Venda','Casa','Synthetic','Recovery','Publicado',true,
                     jsonb_build_object('photos', jsonb_build_array(@key), 'recovery', true),'recovery@example.invalid')
                RETURNING id;
                """, db);
            insert.Parameters.AddWithValue("code", code);
            insert.Parameters.AddWithValue("key", key);
            var propertyId = (Guid)(await insert.ExecuteScalarAsync())!;
            fixtureCreated = true;

            await using var photo = new NpgsqlCommand("INSERT INTO property_photos (id,property_id,storage_key,sort_order) VALUES (gen_random_uuid(),@property,@key,0)", db);
            photo.Parameters.AddWithValue("property", propertyId);
            photo.Parameters.AddWithValue("key", key);
            await photo.ExecuteNonQueryAsync();

            await using var verify = new NpgsqlCommand("SELECT p.code,pp.storage_key,pp.sort_order,p.featured FROM properties p JOIN property_photos pp ON pp.property_id=p.id WHERE p.code=@code", db);
            verify.Parameters.AddWithValue("code", code);
            await using var row = await verify.ExecuteReaderAsync();
            Assert.True(await row.ReadAsync());
            Assert.Equal(code, row.GetString(0));
            Assert.Equal(key, row.GetString(1));
            Assert.Equal(0, row.GetInt32(2));
            Assert.True(row.GetBoolean(3));
            await row.DisposeAsync();

            using var objectResponse = await client.GetObjectAsync(bucket, key);
            await using var objectStream = objectResponse.ResponseStream;
            Assert.Equal(sha, Convert.ToHexString(await SHA256.HashDataAsync(objectStream)).ToLowerInvariant());
        }
        finally
        {
            if (identityValidated && fixtureCreated)
            {
                await using var cleanup = new NpgsqlCommand("DELETE FROM properties WHERE code=@code", db);
                cleanup.Parameters.AddWithValue("code", code);
                await cleanup.ExecuteNonQueryAsync();
            }

            if (identityValidated)
                await client.DeleteObjectAsync(bucket, key);
            client.Dispose();
        }
    }
}
