using System.Text.Json;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

// Armazena contas e favoritos fora do catálogo de imóveis.
public sealed class CustomerAccountStorage(CatalogStorage storage)
{
    private readonly object gate = new();
    private readonly string path = Path.Combine(Path.GetDirectoryName(storage.CatalogPath)!, "customer-accounts.json");
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public CustomerAccount? Find(string username) { lock (gate) return Read().FirstOrDefault(x => x.Username.Equals(username, StringComparison.OrdinalIgnoreCase)); }
    public bool Add(CustomerAccount account) { lock (gate) { var all = Read(); if (all.Any(x => x.Username.Equals(account.Username, StringComparison.OrdinalIgnoreCase))) return false; all.Add(account); Write(all); return true; } }
    public IReadOnlySet<string> GetFavorites(string username) { lock (gate) return (Find(username)?.FavoriteCodes ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase); }
    public void SetFavorite(string username, string code, bool favorite) { lock (gate) { var all = Read(); var account = all.FirstOrDefault(x => x.Username.Equals(username, StringComparison.OrdinalIgnoreCase)); if (account is null && favorite) { account = new CustomerAccount { Username = username }; all.Add(account); } if (account is null) return; if (favorite && !account.FavoriteCodes.Contains(code, StringComparer.OrdinalIgnoreCase)) account.FavoriteCodes.Add(code); if (!favorite) account.FavoriteCodes.RemoveAll(x => x.Equals(code, StringComparison.OrdinalIgnoreCase)); Write(all); } }
    private List<CustomerAccount> Read() => File.Exists(path) ? JsonSerializer.Deserialize<List<CustomerAccount>>(File.ReadAllText(path), Options) ?? [] : [];
    private void Write(List<CustomerAccount> accounts) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); var temp = path + ".tmp"; File.WriteAllText(temp, JsonSerializer.Serialize(accounts, Options)); File.Move(temp, path, true); }
}
