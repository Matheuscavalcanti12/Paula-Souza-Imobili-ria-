using PaulaSouza.Services;
using Xunit;

namespace PaulaSouza.UnitTests;

public sealed class ObjectStorageTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "paulasouza-object-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task LocalStorageStreamsContentAndVerifiesSha256()
    {
        var storage = new LocalObjectStorage(root, new ObjectStorageOptions());
        var content = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("synthetic-photo"));
        var result = await storage.PutAsync("property/photo.jpg", content, "image/jpeg", content.Length);

        Assert.Equal("property/photo.jpg", result.StorageKey);
        Assert.Equal("fa87dfdcebfc3a806b57b9a1ed4409d6e9fca89afc28a72c942ccb79443703f3", result.Sha256);
        Assert.True(await storage.ExistsAsync(result.StorageKey));
        Assert.True(await storage.VerifyIntegrityAsync(result.StorageKey, result.Sha256));
        Assert.Equal("/uploads/property/photo.jpg", storage.ResolveUrl(result.StorageKey));
        await using var read = await storage.OpenReadAsync(result.StorageKey);
        using var reader = new StreamReader(read!);
        Assert.Equal("synthetic-photo", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task LocalStorageRejectsTraversalAndOverwrite()
    {
        var storage = new LocalObjectStorage(root, new ObjectStorageOptions());
        await Assert.ThrowsAsync<ArgumentException>(() => storage.ExistsAsync("../outside.jpg"));
        await storage.PutAsync("photo.jpg", new MemoryStream(new byte[] { 1, 2, 3 }), "image/jpeg", 3);
        await Assert.ThrowsAsync<IOException>(() => storage.PutAsync("photo.jpg", new MemoryStream(new byte[] { 4 }), "image/jpeg", 1));
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
