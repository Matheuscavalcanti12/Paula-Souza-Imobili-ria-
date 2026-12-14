namespace PaulaSouza.Services;

public sealed record ObjectStorageMetadata(string StorageKey, long Length, string? ContentType, string Sha256, DateTimeOffset LastModifiedUtc);
public sealed record ObjectStoragePutResult(string StorageKey, long Length, string Sha256, string? ContentType);

public interface IObjectStorage
{
    Task<ObjectStoragePutResult> PutAsync(string storageKey, Stream content, string? contentType, long? contentLength, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken = default);
    Task<ObjectStorageMetadata?> GetMetadataAsync(string storageKey, CancellationToken cancellationToken = default);
    Task<bool> VerifyIntegrityAsync(string storageKey, string expectedSha256, CancellationToken cancellationToken = default);
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
    string ResolveUrl(string storageKey, bool isPublic = true);
}
