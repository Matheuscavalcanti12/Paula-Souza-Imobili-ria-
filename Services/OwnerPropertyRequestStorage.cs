using System.Text.Json;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

// Persiste solicitações de proprietários separadas do catálogo publicado.
public sealed class JsonOwnerPropertyRequestStorage(CatalogStorage storage)
{
    private static readonly object Gate = new();
    private readonly string path = Path.Combine(Path.GetDirectoryName(storage.CatalogPath)!, "owner-property-requests.json");
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public IReadOnlyList<OwnerPropertyRequest> GetAll() { lock (Gate)
    {
        if (!File.Exists(path)) return [];
        return JsonSerializer.Deserialize<List<OwnerPropertyRequest>>(File.ReadAllText(path), Options) ?? [];
    }}

    public void Add(OwnerPropertyRequest request) { lock (Gate)
    {
        var all = GetAll().ToList();
        all.Insert(0, request);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp, JsonSerializer.Serialize(all, Options)); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }}

    // Atualiza a decisão da imobiliária sem remover o histórico da solicitação.
    public bool UpdateStatus(string id, string status, string note, bool showNoteToOwner)
    {
        if (status is not ("Aceita" or "Recusada")) return false;
        lock (Gate)
        {
            var all = GetAll().ToList();
            var request = all.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (request is null) return false;
            request.Status = status;
            request.ReviewedAt = DateTime.UtcNow;
            request.ReviewNote = note.Trim();
            request.ShowReviewNoteToOwner = showNoteToOwner;
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllText(temp, JsonSerializer.Serialize(all, Options)); File.Move(temp, path, true); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            return true;
        }
    }
}
