using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace PaulaSouza.Services;

public sealed class LocalObjectStorage : IObjectStorage
{
    private readonly string root;
    private readonly ObjectStorageOptions options;

    public LocalObjectStorage(string root, ObjectStorageOptions options)
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root)) throw new ArgumentException("A raiz local deve ser absoluta.", nameof(root));
        this.root = EnsureTrailingSeparator(Path.GetFullPath(root));
        this.options = options;
        Directory.CreateDirectory(this.root);
    }

    public async Task<ObjectStoragePutResult> PutAsync(string storageKey, Stream content, string? contentType, long? contentLength, CancellationToken cancellationToken = default)
    {
        var key = StorageKeyValidator.Normalize(storageKey);
        var path = ResolvePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".uploading";
        try
        {
            long length;
            byte[] digest;
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[64 * 1024];
                length = 0;
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
                {
                    length += read;
                    if (contentLength is not null && length > contentLength.Value) throw new InvalidDataException("O conteúdo excede o tamanho declarado.");
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
                await output.FlushAsync(cancellationToken);
                digest = hash.GetHashAndReset();
            }
            var sha256 = Convert.ToHexString(digest).ToLowerInvariant();
            if (File.Exists(path)) throw new IOException("A storage key já existe; sobrescrita não autorizada.");
            File.Move(temporary, path);
            return new ObjectStoragePutResult(key, length, sha256, contentType);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = ResolvePath(StorageKeyValidator.Normalize(storageKey));
        if (!File.Exists(path)) return Task.FromResult<Stream?>(null);
        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(File.Exists(ResolvePath(StorageKeyValidator.Normalize(storageKey))));
    }

    public async Task<ObjectStorageMetadata?> GetMetadataAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var key = StorageKeyValidator.Normalize(storageKey);
        var path = ResolvePath(key);
        if (!File.Exists(path)) return null;
        var info = new FileInfo(path);
        await using var stream = await OpenReadAsync(key, cancellationToken) ?? throw new FileNotFoundException("Objeto desapareceu durante a leitura.", key);
        var sha256 = await SHA256.HashDataAsync(stream, cancellationToken);
        return new ObjectStorageMetadata(key, info.Length, null, Convert.ToHexString(sha256).ToLowerInvariant(), info.LastWriteTimeUtc);
    }

    public async Task<bool> VerifyIntegrityAsync(string storageKey, string expectedSha256, CancellationToken cancellationToken = default)
    {
        var expected = expectedSha256 ?? string.Empty;
        if (!Regex.IsMatch(expected, "^[0-9a-fA-F]{64}$")) throw new ArgumentException("SHA-256 inválido.", nameof(expectedSha256));
        var metadata = await GetMetadataAsync(storageKey, cancellationToken);
        return metadata is not null && CryptographicOperations.FixedTimeEquals(Convert.FromHexString(metadata.Sha256), Convert.FromHexString(expected));
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = ResolvePath(StorageKeyValidator.Normalize(storageKey));
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public string ResolveUrl(string storageKey, bool isPublic = true)
    {
        if (!isPublic) throw new InvalidOperationException("Objetos privados não possuem URL pública.");
        return options.PublicBaseUrl.TrimEnd('/') + "/" + StorageKeyValidator.Normalize(storageKey);
    }

    private string ResolvePath(string key)
    {
        var full = Path.GetFullPath(Path.Combine(root, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) throw new UnauthorizedAccessException("Storage key fora da raiz autorizada.");
        return full;
    }

    private static string EnsureTrailingSeparator(string path) => path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;
}
