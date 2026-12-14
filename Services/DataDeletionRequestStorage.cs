using System.Text.Json;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

public sealed class JsonDataDeletionRequestStorage(CatalogStorage storage)
{
    private readonly object gate = new();
    private readonly string path = Path.Combine(Path.GetDirectoryName(storage.CatalogPath)!, "data-deletion-requests.json");
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public void Add(DataDeletionRequest request)
    {
        lock (gate)
        {
            var all = File.Exists(path) ? JsonSerializer.Deserialize<List<DataDeletionRequest>>(File.ReadAllText(path), Options) ?? [] : [];
            all.Add(request);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(all, Options));
            File.Move(temp, path, true);
        }
    }
}
