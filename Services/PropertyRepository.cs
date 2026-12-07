using System.Text.Json;
using PaulaSouza.Models;
namespace PaulaSouza.Services;
// A interface separa as páginas da forma como o catálogo é armazenado.
public interface IPropertyRepository { IReadOnlyList<Property> GetAll(); void Save(Property property, string? originalCode); void RegisterView(string code, bool unique); }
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
