using System.Text.Json;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

public sealed class ConsentStorage(CatalogStorage storage)
{
    public const string TermsVersion = "1.0";
    public const string PrivacyVersion = "1.0";
    private readonly object gate = new();
    private readonly string path = Path.Combine(Path.GetDirectoryName(storage.CatalogPath)!, "consents.json");
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private List<ConsentRecord>? cache;

    public void RecordIfNeeded(string username, string role)
    {
        lock (gate)
        {
            var records = cache ??= Read();
            if (records.Any(record =>
                record.Username.Equals(username, StringComparison.OrdinalIgnoreCase) &&
                record.Role.Equals(role, StringComparison.OrdinalIgnoreCase) &&
                record.TermsVersion == TermsVersion &&
                record.PrivacyVersion == PrivacyVersion)) return;

            records.Add(new ConsentRecord
            {
                Username = username,
                Role = role,
                TermsVersion = TermsVersion,
                PrivacyVersion = PrivacyVersion,
                AcceptedAtUtc = DateTimeOffset.UtcNow
            });
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(records, Options));
            File.Move(temporary, path, true);
        }
    }

    private List<ConsentRecord> Read() => File.Exists(path)
        ? JsonSerializer.Deserialize<List<ConsentRecord>>(File.ReadAllText(path), Options) ?? []
        : [];
}
