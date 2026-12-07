using System.Text.Json;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

// Persistência do funil comercial do CRM administrativo.
public sealed class LeadStorage(CatalogStorage storage)
{
    private readonly object gate = new();
    private readonly string path = Path.Combine(Path.GetDirectoryName(storage.CatalogPath)!, "leads.json");
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public IReadOnlyList<Lead> GetAll() { lock (gate) return Read(); }
    public void Add(Lead lead) { lock (gate) { var all = Read(); all.Insert(0, lead); Write(all); } }
    public void UpdateStatus(string id, string status, string notes) { lock (gate) { var all = Read(); var lead = all.FirstOrDefault(x => x.Id == id); if (lead is null) return; lead.Status = status; lead.Notes = notes?.Trim() ?? ""; lead.UpdatedAt = DateTime.UtcNow; Write(all); } }
    private List<Lead> Read() => File.Exists(path) ? JsonSerializer.Deserialize<List<Lead>>(File.ReadAllText(path), Options) ?? [] : [];
    private void Write(List<Lead> leads) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); var temp = path + ".tmp"; File.WriteAllText(temp, JsonSerializer.Serialize(leads, Options)); File.Move(temp, path, true); }
}
