using Microsoft.AspNetCore.Hosting;

namespace PaulaSouza.Services;

// Os arquivos mutáveis de produção devem ficar em um volume persistente, fora da publicação.
public sealed class CatalogStorage : IDisposable
{
    private readonly FileStream? instanceLock;
    public string CatalogPath { get; }
    public string UploadsPath { get; }
    public string? KeysPath { get; }

    public CatalogStorage(IWebHostEnvironment env, IConfiguration config)
    {
        if (env.IsDevelopment())
        {
            CatalogPath = Path.Combine(env.ContentRootPath, "Data", "properties.json");
            UploadsPath = Path.Combine(env.WebRootPath, "uploads");
            KeysPath = Path.Combine(env.ContentRootPath, "Data", "keys");
            Directory.CreateDirectory(KeysPath);
            Directory.CreateDirectory(UploadsPath);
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
        KeysPath = Path.Combine(root, "keys");
        if (!File.Exists(CatalogPath) || !Directory.Exists(UploadsPath) || !Directory.Exists(KeysPath))
            throw new InvalidOperationException("O armazenamento precisa conter data/properties.json e as pastas uploads e keys.");

        // O repositório JSON não coordena vários processos; impedir duas instâncias evita sobrescritas.
        instanceLock = new FileStream(Path.Combine(root, ".instance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    public void Dispose() => instanceLock?.Dispose();
}
