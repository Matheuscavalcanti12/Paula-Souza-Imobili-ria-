using Amazon.S3;
using PaulaSouza.Services;
using System.Security.Cryptography;
using Xunit;

namespace PaulaSouza.IntegrationTests;

public sealed class S3StorageTests
{
    public sealed class SyntheticS3FactAttribute : FactAttribute
    {
        public SyntheticS3FactAttribute()
        {
            if (Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_ENDPOINT") != "http://127.0.0.1:8333" ||
                Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_BUCKET") != "ps-synthetic")
                Skip = "Requires the isolated local synthetic bucket.";
        }
    }

    [SyntheticS3Fact]
    public async Task PrivateBucketPreservesBytesAndRejectsOverwrite()
    {
        const string endpoint = "http://127.0.0.1:8333";
        const string bucket = "ps-synthetic";
        using var client = new AmazonS3Client(Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_ACCESS_KEY"),
            Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_SECRET_KEY"),
            new AmazonS3Config { ServiceURL = endpoint, AuthenticationRegion = "us-east-1", ForcePathStyle = true });
        var storage = new S3CompatibleObjectStorage(client, new ObjectStorageOptions { Bucket = bucket });
        var key = $"uploads/test-{Guid.NewGuid():N}.jpg";
        var bytes = RandomNumberGenerator.GetBytes(131073);
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        Assert.Null(await storage.OpenReadAsync(key));
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                storage.PutAsync(key, new MemoryStream(bytes), "image/jpeg", bytes.Length + 1));
            var result = await storage.PutAsync(key, new MemoryStream(bytes), "image/jpeg", bytes.Length);
            Assert.Equal(sha, result.Sha256);
            Assert.True(await storage.ExistsAsync(key));
            await Assert.ThrowsAsync<IOException>(() =>
                storage.PutAsync(key, new MemoryStream([1]), "image/jpeg", 1));
            Assert.True(await storage.VerifyIntegrityAsync(key, sha));
            Assert.False(await storage.VerifyIntegrityAsync(key, new string('0', 64)));
            using var anonymous = new HttpClient();
            using var response = await anonymous.GetAsync($"{endpoint}/{bucket}/{key}");
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, response.StatusCode);
        }
        finally { await storage.DeleteAsync(key); }
        Assert.False(await storage.ExistsAsync(key));
    }
}
