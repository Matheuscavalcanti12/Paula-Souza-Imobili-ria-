using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using System.Security.Cryptography;

namespace PaulaSouza.Services;

public sealed class S3CompatibleObjectStorage : IObjectStorage
{
    private readonly IAmazonS3 client;
    private readonly ObjectStorageOptions options;
    private readonly OperationalTelemetry? telemetry;

    public S3CompatibleObjectStorage(IAmazonS3 client, ObjectStorageOptions options, OperationalTelemetry? telemetry = null)
    {
        this.client = client;
        this.options = options;
        this.telemetry = telemetry;
        if (string.IsNullOrWhiteSpace(options.Bucket)) throw new InvalidOperationException("ObjectStorage:Bucket não configurado.");
    }

    public async Task<ObjectStoragePutResult> PutAsync(string storageKey, Stream content, string? contentType, long? contentLength, CancellationToken cancellationToken = default)
    {
        telemetry?.CountStorageOperation("put");
        var key = StorageKeyValidator.Normalize(storageKey);
        if (await ExistsAsync(key, cancellationToken)) throw new IOException("A storage key já existe; sobrescrita não autorizada.");
        var temporaryPath = Path.Combine(Path.GetTempPath(), "paulasouza-object-" + Guid.NewGuid().ToString("N") + ".uploading");
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var temporary = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var buffer = new byte[64 * 1024];
                long length = 0;
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
                {
                    length += read;
                    if (contentLength is not null && length > contentLength.Value) throw new InvalidDataException("O conteúdo excede o tamanho declarado.");
                    hash.AppendData(buffer, 0, read);
                    await temporary.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                await temporary.FlushAsync(cancellationToken);
            }
            var digest = hash.GetHashAndReset();
            await using var upload = new FileStream(temporaryPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (contentLength.HasValue && contentLength != upload.Length) throw new InvalidDataException("Tamanho declarado incorreto.");
            var request = new PutObjectRequest { BucketName = options.Bucket, Key = key, InputStream = upload, ContentType = contentType, AutoCloseStream = false };
            request.Headers["If-None-Match"] = "*";
            await client.PutObjectAsync(request, cancellationToken);
            return new ObjectStoragePutResult(key, upload.Length, Convert.ToHexString(digest).ToLowerInvariant(), contentType);
        }
        finally { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
    }

    public async Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        telemetry?.CountStorageOperation("get");
        try
        {
            var response = await client.GetObjectAsync(new GetObjectRequest { BucketName = options.Bucket, Key = StorageKeyValidator.Normalize(storageKey) }, cancellationToken);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return null; }
    }

    public async Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        telemetry?.CountStorageOperation("head");
        try { await client.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = options.Bucket, Key = StorageKeyValidator.Normalize(storageKey) }, cancellationToken); return true; }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return false; }
    }

    public async Task<ObjectStorageMetadata?> GetMetadataAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        telemetry?.CountStorageOperation("metadata");
        var key = StorageKeyValidator.Normalize(storageKey);
        try
        {
            var metadata = await client.GetObjectMetadataAsync(new GetObjectMetadataRequest { BucketName = options.Bucket, Key = key }, cancellationToken);
            await using var stream = await OpenReadAsync(key, cancellationToken) ?? throw new FileNotFoundException("Objeto não encontrado.", key);
            var sha256 = await SHA256.HashDataAsync(stream, cancellationToken);
            return new ObjectStorageMetadata(key, metadata.ContentLength, metadata.Headers.ContentType, Convert.ToHexString(sha256).ToLowerInvariant(), metadata.LastModified.ToUniversalTime());
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return null; }
    }

    public async Task<bool> VerifyIntegrityAsync(string storageKey, string expectedSha256, CancellationToken cancellationToken = default)
    {
        var expected = expectedSha256 ?? string.Empty;
        if (!System.Text.RegularExpressions.Regex.IsMatch(expected, "^[0-9a-fA-F]{64}$")) throw new ArgumentException("SHA-256 inválido.", nameof(expectedSha256));
        var metadata = await GetMetadataAsync(storageKey, cancellationToken);
        return metadata is not null && CryptographicOperations.FixedTimeEquals(Convert.FromHexString(metadata.Sha256), Convert.FromHexString(expected));
    }

    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default) => await client.DeleteObjectAsync(new DeleteObjectRequest { BucketName = options.Bucket, Key = StorageKeyValidator.Normalize(storageKey) }, cancellationToken);

    public string ResolveUrl(string storageKey, bool isPublic = true)
    {
        if (!isPublic) throw new InvalidOperationException("Objetos privados não possuem URL pública.");
        if (!string.IsNullOrWhiteSpace(options.PublicBaseUrl)) return options.PublicBaseUrl.TrimEnd('/') + "/" + StorageKeyValidator.Normalize(storageKey);
        return client.GetPreSignedURL(new GetPreSignedUrlRequest { BucketName = options.Bucket, Key = StorageKeyValidator.Normalize(storageKey), Expires = DateTime.UtcNow.AddMinutes(5), Verb = HttpVerb.GET });
    }
}
