using Microsoft.AspNetCore.Hosting;

namespace PaulaSouza.Services;

// Os arquivos mutáveis de produção devem ficar em um volume persistente, fora da publicação.
public sealed class CatalogStorage : IDisposable
{
    private readonly FileStream? instanceLock;
    public string CatalogPath { get; }
    public string UploadsPath { get; }
    public string? SecondaryUploadsPath { get; }
    public string? LegacyUploadsPath { get; }
    public string RuntimeDataPath { get; }
    public string? KeysPath { get; }

    public CatalogStorage(IWebHostEnvironment env, IConfiguration config)
    {
        if (env.IsDevelopment() && !config.GetValue<bool>("Storage:Shared"))
        {
            CatalogPath = Path.Combine(env.ContentRootPath, "Data", "properties.json");
            RuntimeDataPath = Path.Combine(env.ContentRootPath, "runtime-data");
            var projectUploadsPath = Path.Combine(RuntimeDataPath, "uploads");
            var localUploadsPath = Path.Combine(Path.GetTempPath(), "PaulaSouza", "uploads");
            LegacyUploadsPath = Path.Combine(env.WebRootPath, "uploads");
            KeysPath = Path.Combine(env.ContentRootPath, "Data", "keys");
            Directory.CreateDirectory(RuntimeDataPath);
            Directory.CreateDirectory(projectUploadsPath);
            if (CanWrite(projectUploadsPath))
            {
                UploadsPath = projectUploadsPath;
                SecondaryUploadsPath = null;
            }
            else if (CanWrite(localUploadsPath))
            {
                UploadsPath = localUploadsPath;
                SecondaryUploadsPath = projectUploadsPath;
            }
            else throw new UnauthorizedAccessException("Nenhuma pasta de upload gravável foi encontrada.");
            Directory.CreateDirectory(LegacyUploadsPath);
            Directory.CreateDirectory(KeysPath);
            return;
        }

        var root = config["Storage:Root"];
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
            throw new InvalidOperationException("Em produção, configure Storage:Root com um caminho absoluto de armazenamento persistente.");
        root = Path.GetFullPath(root);
        var publicRoot = Path.GetFullPath(env.WebRootPath) + Path.DirectorySeparatorChar;
        if ((root + Path.DirectorySeparatorChar).StartsWith(publicRoot, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidOperationException("O armazenamento de produção não pode ficar dentro da pasta pública wwwroot.");
        CatalogPath = Path.Combine(root, "data", "properties.json");
        UploadsPath = Path.Combine(root, "uploads");
        SecondaryUploadsPath = null;
        LegacyUploadsPath = null;
        RuntimeDataPath = Path.Combine(root, "data");
        KeysPath = Path.Combine(root, "keys");
        if (!Directory.Exists(UploadsPath) || !Directory.Exists(KeysPath))
            throw new InvalidOperationException("O armazenamento precisa conter as pastas uploads e keys. Os imóveis são lidos exclusivamente do PostgreSQL.");

        // Os serviços operacionais ativos usam PostgreSQL. Preserve a exclusividade no modo local.
        var shared = config.GetValue<bool>("Storage:Shared");
        if (shared && (config["ObjectStorage:Provider"] != "S3" || string.IsNullOrWhiteSpace(config.GetConnectionString("Redis"))))
            throw new InvalidOperationException("Storage:Shared exige S3 e Redis.");
        instanceLock = new FileStream(Path.Combine(root, ".instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite,
            shared ? FileShare.ReadWrite : FileShare.None);
    }

    public void Dispose() => instanceLock?.Dispose();

    private static bool CanWrite(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var probe = Path.Combine(directory, ".write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
