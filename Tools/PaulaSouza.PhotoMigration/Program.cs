using Amazon.Runtime;
using Amazon.S3;
using PaulaSouza.Services;
using System.Text.Json;

var options = ParseArgs(args);
var manifestPath = Required(options, "manifest");
var sourceRoot = Required(options, "source-root");
var reportPath = options.TryGetValue("report", out var report) && !string.IsNullOrWhiteSpace(report) ? report : Path.Combine(Path.GetDirectoryName(manifestPath)!, "object-migration-s3-report.json");
var destination = options.TryGetValue("destination", out var destinationValue) && !string.IsNullOrWhiteSpace(destinationValue) ? destinationValue : "S3";
var apply = options.ContainsKey("apply");
var maxConcurrent = options.TryGetValue("max-concurrent", out var maxValue) && int.TryParse(maxValue, out var parsed) ? Math.Clamp(parsed, 1, 8) : 2;

if (!File.Exists(manifestPath)) throw new FileNotFoundException("Manifesto não encontrado.", manifestPath);
if (!Directory.Exists(sourceRoot)) throw new DirectoryNotFoundException(sourceRoot);

var localStorageRoot = Directory.Exists(Path.Combine(sourceRoot, "wwwroot")) ? Path.Combine(sourceRoot, "wwwroot") : sourceRoot;
var storageOptions = new ObjectStorageOptions { Provider = "Local", Root = localStorageRoot };
IObjectStorage source = new LocalObjectStorage(localStorageRoot, storageOptions);
IObjectStorage target;
if (destination.Equals("S3", StringComparison.OrdinalIgnoreCase))
{
    var endpoint = RequiredEnv("OBJECT_STORAGE_S3_ENDPOINT");
    var bucket = RequiredEnv("OBJECT_STORAGE_S3_BUCKET");
    var accessKey = RequiredEnv("OBJECT_STORAGE_S3_ACCESS_KEY");
    var secretKey = RequiredEnv("OBJECT_STORAGE_S3_SECRET_KEY");
    var s3Options = new ObjectStorageOptions { Provider = "S3", Endpoint = endpoint, Bucket = bucket, AccessKey = accessKey, SecretKey = secretKey, Region = Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_REGION") ?? "us-east-1", ForcePathStyle = !string.Equals(Environment.GetEnvironmentVariable("OBJECT_STORAGE_S3_FORCE_PATH_STYLE"), "false", StringComparison.OrdinalIgnoreCase), TimeoutSeconds = 30 };
    var config = new AmazonS3Config { ServiceURL = endpoint, ForcePathStyle = s3Options.ForcePathStyle, Timeout = TimeSpan.FromSeconds(s3Options.TimeoutSeconds), AuthenticationRegion = s3Options.Region };
    target = new S3CompatibleObjectStorage(new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), config), s3Options);
}
else if (destination.Equals("Local", StringComparison.OrdinalIgnoreCase))
{
    target = new LocalObjectStorage(Required(options, "destination-root"), new ObjectStorageOptions { Provider = "Local", Root = Required(options, "destination-root") });
}
else throw new ArgumentException("destination deve ser S3 ou Local.");

using var document = JsonDocument.Parse(await File.ReadAllTextAsync(manifestPath));
var items = document.RootElement.GetProperty("Items").EnumerateArray().Where(x => x.TryGetProperty("Exists", out var exists) && exists.GetBoolean() && x.TryGetProperty("StorageKey", out var key) && !string.IsNullOrWhiteSpace(key.GetString())).ToArray();
var semaphore = new SemaphoreSlim(maxConcurrent);
var results = new System.Collections.Concurrent.ConcurrentBag<object>();
var failures = 0;
await Task.WhenAll(items.Select(async item =>
{
    await semaphore.WaitAsync();
    try
    {
        var storageKey = StorageKey(item.GetProperty("StorageKey").GetString()!);
        var sourcePath = Path.Combine(sourceRoot, item.GetProperty("StoragePath").GetString()!.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(sourcePath)) { Interlocked.Increment(ref failures); results.Add(new { StorageKey = storageKey, Status = "missing-source" }); return; }
        var expected = item.TryGetProperty("Sha256", out var hash) ? hash.GetString() : null;
        var sourceMetadata = await source.GetMetadataAsync(storageKey);
        if (sourceMetadata is null || !File.Exists(sourcePath)) { Interlocked.Increment(ref failures); results.Add(new { StorageKey = storageKey, Status = "missing-source" }); return; }
        if (!string.IsNullOrWhiteSpace(expected) && !sourceMetadata.Sha256.Equals(expected, StringComparison.OrdinalIgnoreCase)) { Interlocked.Increment(ref failures); results.Add(new { StorageKey = storageKey, Status = "source-hash-mismatch" }); return; }
        var existing = await target.GetMetadataAsync(storageKey);
        if (existing is not null)
        {
            var same = existing.Sha256.Equals(sourceMetadata.Sha256, StringComparison.OrdinalIgnoreCase);
            if (!same) Interlocked.Increment(ref failures);
            results.Add(new { StorageKey = storageKey, Status = same ? "already-present" : "conflict", existing.Sha256, existing.Length });
            return;
        }
        if (!apply) { results.Add(new { StorageKey = storageKey, Status = "planned", Sha256 = sourceMetadata.Sha256, Length = sourceMetadata.Length }); return; }
        await using var stream = await source.OpenReadAsync(storageKey) ?? throw new FileNotFoundException("Objeto de origem não encontrado.", storageKey);
        var mime = Path.GetExtension(storageKey).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp",
            _ => sourceMetadata.ContentType
        };
        var put = await target.PutAsync(storageKey, stream, mime, sourceMetadata.Length);
        if (!put.Sha256.Equals(sourceMetadata.Sha256, StringComparison.OrdinalIgnoreCase) || !await target.VerifyIntegrityAsync(storageKey, sourceMetadata.Sha256)) throw new InvalidDataException("Falha na verificação pós-upload.");
        results.Add(new { StorageKey = storageKey, Status = "uploaded", Sha256 = put.Sha256, Length = put.Length });
    }
    catch (Exception ex) when (ex is IOException or AmazonS3Exception or HttpRequestException or InvalidDataException or TaskCanceledException)
    {
        Interlocked.Increment(ref failures);
        results.Add(new { StorageKey = item.GetProperty("StorageKey").GetString(), Status = "failed", Error = ex.GetType().Name, Code = (ex as AmazonS3Exception)?.ErrorCode });
    }
    finally { semaphore.Release(); }
}));

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath))!);
await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(new { GeneratedAtUtc = DateTimeOffset.UtcNow, DryRun = !apply, Destination = destination, Items = results }, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"Relatório de migração: {reportPath}");
if (failures > 0) Environment.ExitCode = 1;

static Dictionary<string, string?> ParseArgs(string[] args) { var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase); for (var i = 0; i < args.Length; i++) { if (!args[i].StartsWith("--")) continue; var key = args[i][2..]; result[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : null; } return result; }
static string Required(Dictionary<string, string?> values, string key) => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException($"--{key} é obrigatório.");
static string RequiredEnv(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : throw new InvalidOperationException($"Variável {name} não configurada.");
static string StorageKey(string value) => StorageKeyValidatorPublic.Normalize(value);

static class StorageKeyValidatorPublic
{
    public static string Normalize(string value) { var key = value.Trim().Replace('\\', '/').TrimStart('/'); if (key.Length == 0 || key.Length > 512 || key.Split('/').Any(x => x is "" or "." or "..") || Path.IsPathRooted(key) || key.Contains(':')) throw new ArgumentException("Storage key inválida."); return key; }
}
