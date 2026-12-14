using System.Text.Json;
using PaulaSouza.Models;
namespace PaulaSouza.Services;
public sealed class JsonPropertyHistoryStorage(CatalogStorage storage)
{
    private readonly object gate = new(); private readonly string path = Path.Combine(storage.RuntimeDataPath, "property-history.json"); private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public void Add(PropertyHistory item) { lock (gate) { var all = Read(); all.Insert(0, item); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, JsonSerializer.Serialize(all, Options)); } }
    public IReadOnlyList<PropertyHistory> GetAll() { lock (gate) return Read(); }
    public IReadOnlyList<PropertyHistory> Get(string code) { lock (gate) return Read().Where(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)).ToList(); }
    private List<PropertyHistory> Read() => File.Exists(path) ? JsonSerializer.Deserialize<List<PropertyHistory>>(File.ReadAllText(path), Options) ?? [] : [];
}
