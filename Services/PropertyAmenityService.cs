using PaulaSouza.Models;

namespace PaulaSouza.Services;

// Converte os códigos técnicos vindos de portais em características públicas compreensíveis.
public static class PropertyAmenityService
{
    private static readonly IReadOnlyDictionary<string, string> KnownAmenities =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ELECTRIC_GATE"] = "Portão eletrônico",
            ["LAUNDRY_ROOM"] = "Área de serviço",
            ["BALCONY"] = "Sacada",
            ["BREAKFAST_NOOK"] = "Copa",
            ["SPORTS_COURT"] = "Quadra esportiva",
            ["CABINET_HOME_THEATER"] = "Armário no home theater",
            ["CABINET_BATHROOM"] = "Armário no banheiro",
            ["CABINET_KITCHEN"] = "Armários na cozinha",
            ["POOL"] = "Piscina",
            ["BARBECUE"] = "Churrasqueira",
            ["ELEVATOR"] = "Elevador",
            ["CONCIERGE"] = "Portaria",
            ["INTERCOM"] = "Interfone",
            ["GARDEN"] = "Jardim",
            ["FURNISHED"] = "Mobiliado",
            ["AIR_CONDITIONING"] = "Ar-condicionado"
        };

    public static IReadOnlyList<string> PublicNames(Property property) =>
        property.Amenities
            .Select(PublicName)
            .Where(x => x is not null)
            .Select(x => x!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string? PublicName(string value)
    {
        var normalized = value.Trim();
        if (normalized.Length == 0) return null;
        if (KnownAmenities.TryGetValue(normalized, out var translated)) return translated;

        // Códigos sem tradução são metadados do portal, não texto para o cliente.
        if (normalized.Contains('_') || normalized.All(c => !char.IsLetter(c) || !char.IsLower(c))) return null;
        return normalized;
    }
}
