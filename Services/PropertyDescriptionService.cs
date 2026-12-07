using PaulaSouza.Models;

namespace PaulaSouza.Services;

// Gera uma descrição pública formal e contextualizada pelo bairro, sem expor o endereço exato.
public static class PropertyDescriptionService
{
    // Referências verificadas em fontes públicas de Bauru; o texto indica a região, não distância precisa.
    private static readonly (string[] Terms, string Points)[] NeighborhoodGuides =
    [
        (["Vila Cidade Universitária", "Vila Nova Cidade Universitária", "Jardim Infante Dom Henrique", "Jardim Aeroporto"], "Campus USP de Bauru, Hospital de Reabilitação de Anomalias Craniofaciais da USP (Centrinho), Bauru Shopping e Avenida Nações Unidas"),
        (["Vila Aviação"], "Avenida Getúlio Vargas, Bauru Shopping e o eixo de comércio, restaurantes, academias e serviços da região"),
        (["Centro"], "Praça Rui Barbosa, comércio central, bancos, restaurantes, serviços e transporte urbano"),
        (["Jardim Estoril", "Parque Jardim Europa"], "Avenida Getúlio Vargas, Confiança Nações, Bauru Shopping e serviços comerciais da região"),
        (["Higienópolis"], "Avenida Duque de Caxias, Avenida Rodrigues Alves, Rodovia Marechal Rondon e a estrutura comercial de Bauru"),
        (["Jardim Ouro Verde"], "UBS/Unidade de Saúde da Família Jardim Ouro Verde, comércio local, mercados, farmácias e serviços públicos da região"),
        (["Vila Cardia", "Jardim Marambá", "Jardim Brasil"], "Bauru Shopping, Praça da Paz, Avenida Nações Unidas e o comércio e serviços do eixo sul da cidade")
    ];

    public static string Build(Property property)
    {
        var purpose = property.AdditionalPurpose == "Locação" ? "para venda e locação" : property.Purpose.Equals("Venda", StringComparison.OrdinalIgnoreCase) ? "para venda" : "para locação";
        var details = new List<string>();
        if (property.Area > 0) details.Add($"{property.Area:0.##} m² de área");
        if (property.Bedrooms > 0) details.Add($"{property.Bedrooms} quarto{(property.Bedrooms == 1 ? "" : "s")}");
        if (property.Suites > 0) details.Add($"{property.Suites} suíte{(property.Suites == 1 ? "" : "s")}");
        if (property.Bathrooms > 0) details.Add($"{property.Bathrooms} banheiro{(property.Bathrooms == 1 ? "" : "s")}");
        if (property.Parking >= 0) details.Add($"{property.Parking} vaga{(property.Parking == 1 ? "" : "s")} de garagem");

        var text = $"Este {property.Type.ToLowerInvariant()} está disponível {purpose} em {property.District}, {property.City}.";
        if (details.Count == 1) text += $" O imóvel conta com {details[0]}.";
        else if (details.Count > 1) text += $" O imóvel conta com {string.Join(", ", details[..^1])} e {details[^1]}.";
        if (!string.IsNullOrWhiteSpace(property.Condo)) text += $" Está localizado no condomínio {property.Condo}, uma opção prática para quem busca segurança e conveniência.";
        if (property.Amenities is { Length: > 0 }) text += $" Entre os diferenciais informados estão {string.Join(", ", property.Amenities.Take(5))}.";

        var guide = NeighborhoodGuides.FirstOrDefault(x => x.Terms.Any(term => property.District.Contains(term, StringComparison.OrdinalIgnoreCase)));
        text += guide.Points is not null
            ? $" Na região, destacam-se {guide.Points}."
            : $" O bairro oferece comércio local, mercados, farmácias, escolas, serviços e acesso às principais vias de {property.City}; os pontos disponíveis variam conforme a localização dentro da região.";
        return text;
    }
}
