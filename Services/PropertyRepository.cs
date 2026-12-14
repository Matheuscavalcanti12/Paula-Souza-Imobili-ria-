using System.Text.Json;
using PaulaSouza.Models;
namespace PaulaSouza.Services;
// A interface separa as páginas da forma como o catálogo é armazenado.
public sealed record PropertyCatalogQuery(
 string? Purpose = null,
 string? Type = null,
 string? Location = null,
 string? City = null,
 string? Code = null,
 decimal? MinPrice = null,
 decimal? MaxPrice = null,
 int? Bedrooms = null,
 string? Sort = null,
 IReadOnlyList<string>? Codes = null);

public interface IPropertyRepository {
 IReadOnlyList<Property> GetAll();
 Task<IReadOnlyList<Property>> SearchPublishedAsync(PropertyCatalogQuery query, CancellationToken ct = default);
 Task<Property?> GetPublishedAsync(string code, CancellationToken ct = default);
 void Save(Property property, string? originalCode);
 void RegisterView(string code, bool unique);
}
public sealed class JsonPropertyRepository(CatalogStorage storage) : IPropertyRepository {
 // O bloqueio protege leituras e gravações concorrentes dentro deste processo.
 private static readonly object Gate = new();
 private string Pathname => storage.CatalogPath;
 private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
 private IReadOnlyList<Property>? cached;
 private DateTime cachedWriteTime;
 private long cachedLength = -1;
 // Evita reler e desserializar todo o arquivo em cada visita, mas detecta edições externas.
 public IReadOnlyList<Property> GetAll() { lock(Gate) {
  var file=new FileInfo(Pathname);
  if(cached is null || file.LastWriteTimeUtc!=cachedWriteTime || file.Length!=cachedLength) {
   cached=Read().AsReadOnly(); cachedWriteTime=file.LastWriteTimeUtc; cachedLength=file.Length;
  }
  return cached;
 } }
 public Task<IReadOnlyList<Property>> SearchPublishedAsync(PropertyCatalogQuery query, CancellationToken ct = default)
 {
  ct.ThrowIfCancellationRequested();
  IEnumerable<Property> result = GetAll().Where(p => p.Status == "Publicado");
  if (!string.IsNullOrWhiteSpace(query.Purpose)) result = result.Where(p => p.Purpose.Equals(query.Purpose, StringComparison.OrdinalIgnoreCase) || p.AdditionalPurpose.Equals(query.Purpose, StringComparison.OrdinalIgnoreCase));
  if (!string.IsNullOrWhiteSpace(query.Type)) result = result.Where(p => p.Type.Equals(query.Type, StringComparison.OrdinalIgnoreCase));
  if (!string.IsNullOrWhiteSpace(query.City)) result = result.Where(p => p.City.Equals(query.City, StringComparison.OrdinalIgnoreCase));
  if (!string.IsNullOrWhiteSpace(query.Code)) result = result.Where(p => p.Code.Contains(query.Code, StringComparison.OrdinalIgnoreCase));
  if (query.Bedrooms is not null) result = result.Where(p => p.Bedrooms >= query.Bedrooms.Value);
  if (query.MinPrice is not null) result = result.Where(p => p.Price >= query.MinPrice.Value);
  if (query.MaxPrice is not null) result = result.Where(p => p.Price <= query.MaxPrice.Value);
  if (query.Codes is { Count: > 0 }) result = result.Where(p => query.Codes.Contains(p.Code, StringComparer.OrdinalIgnoreCase));
  result = query.Sort switch { "price" => result.OrderBy(p => p.Price == 0).ThenBy(p => p.Price), "price-desc" => result.OrderByDescending(p => p.Price), _ => result.OrderByDescending(p => p.Featured).ThenBy(p => p.Code) };
  return Task.FromResult<IReadOnlyList<Property>>(result.ToList());
 }
 public async Task<Property?> GetPublishedAsync(string code, CancellationToken ct = default)
  => (await SearchPublishedAsync(new PropertyCatalogQuery(Code: code), ct)).FirstOrDefault(p => p.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
 private List<Property> Read() => JsonSerializer.Deserialize<List<Property>>(File.ReadAllText(Pathname),Options) ?? [];
 public void Save(Property property, string? originalCode) { lock(Gate) {
  var all=Read();
  if(all.Any(p=>p.Code.Equals(property.Code,StringComparison.OrdinalIgnoreCase) && !p.Code.Equals(originalCode,StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Já existe um imóvel com este código.");
  var index=all.FindIndex(p=>p.Code.Equals(originalCode,StringComparison.OrdinalIgnoreCase));
  if(originalCode is not null && index<0) throw new InvalidOperationException("O imóvel não foi encontrado.");
  if(index<0) all.Add(property); else all[index]=property;
  // Grava primeiro em arquivo temporário e só depois substitui o catálogo.
  var temporary=Pathname+"."+Guid.NewGuid().ToString("N")+".tmp";
  try { File.WriteAllText(temporary,JsonSerializer.Serialize(all,Options)); File.Move(temporary,Pathname,true); cached=null; } finally { if(File.Exists(temporary)) File.Delete(temporary); }
 } }
 public void RegisterView(string code, bool unique) { lock(Gate) {
  var all=Read(); var index=all.FindIndex(p=>p.Code.Equals(code,StringComparison.OrdinalIgnoreCase)); if(index<0)return;
  var p=all[index]; all[index]=p with { ViewCount=p.ViewCount+1, UniqueViewerCount=p.UniqueViewerCount+(unique?1:0) };
  var temporary=Pathname+"."+Guid.NewGuid().ToString("N")+".tmp"; try { File.WriteAllText(temporary,JsonSerializer.Serialize(all,Options)); File.Move(temporary,Pathname,true); cached=null; } finally { if(File.Exists(temporary))File.Delete(temporary); }
 } }
}
