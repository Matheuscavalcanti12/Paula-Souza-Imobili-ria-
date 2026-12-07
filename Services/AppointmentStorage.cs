using System.Text.Json;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

// Armazena solicitações de visita fora do catálogo público e permite listá-las no admin.
public sealed class AppointmentStorage(CatalogStorage storage)
{
 private readonly object gate=new();
    // Todos os dados mutáveis usam o mesmo volume persistente configurado em produção.
    private string Pathname=>Path.Combine(Path.GetDirectoryName(storage.CatalogPath)!,"appointments.json");
 private static readonly JsonSerializerOptions Options=new(JsonSerializerDefaults.Web){WriteIndented=true};
 public IReadOnlyList<Appointment> GetAll(){lock(gate){if(!File.Exists(Pathname))return [];return JsonSerializer.Deserialize<List<Appointment>>(File.ReadAllText(Pathname),Options)??[];}}
 public void Add(Appointment appointment){lock(gate){var all=GetAll().ToList();all.Add(appointment);Directory.CreateDirectory(Path.GetDirectoryName(Pathname)!);File.WriteAllText(Pathname,JsonSerializer.Serialize(all,Options));}}
}
