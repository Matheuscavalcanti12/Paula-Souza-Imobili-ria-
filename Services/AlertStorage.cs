using System.Text.Json;
using PaulaSouza.Models;
namespace PaulaSouza.Services;
public sealed class JsonAlertStorage(CatalogStorage storage)
{
    private readonly object gate = new(); private readonly string path = Path.Combine(Path.GetDirectoryName(storage.CatalogPath)!, "property-alerts.json"); private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public void Add(PropertyAlert alert) { lock (gate) { var all = Read(); all.Insert(0, alert); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, JsonSerializer.Serialize(all, Options)); } }
    public IReadOnlyList<PropertyAlert> GetAll() { lock (gate) return Read(); }
    private List<PropertyAlert> Read() => File.Exists(path) ? JsonSerializer.Deserialize<List<PropertyAlert>>(File.ReadAllText(path), Options) ?? [] : [];
}
