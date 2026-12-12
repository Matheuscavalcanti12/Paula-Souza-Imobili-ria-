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
        var originalTitle = string.IsNullOrWhiteSpace(property.Title) ? "" : property.Title.Trim();
        var titleKey = Normalize(originalTitle);
        var type = string.IsNullOrWhiteSpace(property.Type) ? "Imóvel" : property.Type.Trim();
        var typeLower = type.ToLowerInvariant();
        var classification = titleKey.Contains("comercial") || typeLower.Contains("comercial") || typeLower.Contains("sala") ? "comercial" : "residencial";
        var neighborhood = string.IsNullOrWhiteSpace(property.District) ? property.City : property.District;
        var locationPhrase = BuildLocationPhrase(property, neighborhood);
        var publicAmenities = PropertyAmenityService.PublicNames(property).ToList();
        var titleHighlights = BuildTitleHighlights(titleKey, property, publicAmenities);
        var principal = publicAmenities.FirstOrDefault()
            ?? titleHighlights.FirstOrDefault(x => x.Label is not null).Label
            ?? (property.Area > 0 ? $"{property.Area:0.##} m² de área construída" : !string.IsNullOrWhiteSpace(property.Condo) ? $"localização no condomínio {property.Condo}" : "configuração compatível com o cadastro");

        var attributes = new List<string>();
        if (property.Area > 0) attributes.Add($"{property.Area:0.##} m² de área construída");
        if (property.LandArea > 0) attributes.Add($"{property.LandArea:0.##} m² de área do terreno");
        if (property.Bedrooms > 0) attributes.Add($"{property.Bedrooms} dormitório{(property.Bedrooms == 1 ? "" : "s")}");
        if (property.Suites > 0) attributes.Add($"{property.Suites} suíte{(property.Suites == 1 ? "" : "s")}");
        if (property.Bathrooms > 0) attributes.Add($"{property.Bathrooms} banheiro{(property.Bathrooms == 1 ? "" : "s")}");
        if (property.Parking > 0) attributes.Add($"{property.Parking} vaga{(property.Parking == 1 ? "" : "s")} de garagem");
        attributes.AddRange(publicAmenities);
        attributes.AddRange(titleHighlights.Where(x => x.Label is not null).Select(x => x.Label!));

        var benefits = new List<string>();
        if (property.Area > 0 || property.Bedrooms > 0) benefits.Add("conforto");
        if (property.Bathrooms > 0 || publicAmenities.Count > 0) benefits.Add("funcionalidade");
        if (property.Parking > 0 || !string.IsNullOrWhiteSpace(property.District)) benefits.Add("praticidade no dia a dia");
        if (benefits.Count == 0) benefits.Add("uma configuração coerente com os dados informados");

        var environmentFeatures = publicAmenities.Count > 0 ? string.Join(", ", publicAmenities.Take(5)) : "ambientes dimensionados conforme as informações cadastradas";
        var titleForHeading = string.IsNullOrWhiteSpace(originalTitle) ? $"{type} {classification} com {principal} – {neighborhood}" : originalTitle;
        var text = $"# {titleForHeading}\n\n";
        text += $"Conheça este(a) {typeLower}, localizado(a) {locationPhrase}, que reúne {JoinNatural(attributes.Take(5))}, proporcionando {JoinNatural(benefits)}.\n\n";
        text += $"Com ambientes que incluem {environmentFeatures}, o imóvel oferece uma configuração que valoriza o conforto, a funcionalidade e a praticidade no dia a dia.\n\n";
        text += "Características do imóvel:\n";
        foreach (var item in BuildCharacteristicBullets(property, publicAmenities)) text += $"- {item};\n";
        if (attributes.Count == 0) text += "- Consulte a equipe para confirmar as características disponíveis;\n";
        text += "\nDiferenciais:\n\n";
        var titleNotes = titleHighlights.Where(x => !string.IsNullOrWhiteSpace(x.Description)).Select(x => x.Description!).ToList();
        var registeredDifferentials = publicAmenities.Count > 0 || !string.IsNullOrWhiteSpace(property.Condo)
            ? $"O imóvel conta com {(publicAmenities.Count > 0 ? JoinNatural(publicAmenities) : "a localização informada")}{(publicAmenities.Count > 0 && !string.IsNullOrWhiteSpace(property.Condo) ? $" e está localizado no condomínio {property.Condo}" : publicAmenities.Count == 0 ? $" no condomínio {property.Condo}" : "")}.\n\n"
            : "";
        text += string.Join(" ", titleNotes);
        if (registeredDifferentials.Length > 0) text += registeredDifferentials;
        if (titleNotes.Count == 0 && registeredDifferentials.Length == 0) text += "Os diferenciais serão confirmados conforme as informações complementares do cadastro.\n\n";
        text += "Localização:\n\n";
        var guide = NeighborhoodGuides.FirstOrDefault(x => x.Terms.Any(term => property.District.Contains(term, StringComparison.OrdinalIgnoreCase)));
        text += guide.Points is not null
            ? $"Situado {locationPhrase}, com acesso a {guide.Points}.\n\n"
            : $"Situado {locationPhrase}. Consulte a equipe para obter informações específicas sobre os serviços e acessos da região.\n\n";
        text += "Conheça de perto todos os diferenciais deste imóvel. Entre em contato com a Paula Souza Imobiliária e agende sua visita.";
        return text;
    }

    private static IEnumerable<string> BuildCharacteristicBullets(Property property, IReadOnlyList<string> amenities)
    {
        if (property.Area > 0) yield return $"Área construída: {property.Area:0.##} m²";
        if (property.LandArea > 0) yield return $"Área do terreno: {property.LandArea:0.##} m²";
        if (property.Bedrooms > 0) yield return property.Suites > 0 ? $"{property.Bedrooms} dormitórios, sendo {property.Suites} suítes" : $"{property.Bedrooms} dormitórios";
        if (property.Bathrooms > 0) yield return $"{property.Bathrooms} banheiro{(property.Bathrooms == 1 ? "" : "s")}";
        if (property.Parking > 0) yield return $"{property.Parking} vaga{(property.Parking == 1 ? "" : "s")} de garagem";
        foreach (var amenity in amenities) yield return amenity;
    }

    private static string JoinNatural(IEnumerable<string> values)
    {
        var items = values.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        return items.Count switch
        {
            0 => "os dados informados",
            1 => items[0],
            2 => $"{items[0]} e {items[1]}",
            _ => $"{string.Join(", ", items[..^1])} e {items[^1]}"
        };
    }

    private static IReadOnlyList<(string? Label, string? Description)> BuildTitleHighlights(string title, Property property, IReadOnlyCollection<string> amenities)
    {
        var highlights = new List<(string?, string?)>();
        var hasAmenity = (string name) => amenities.Contains(name, StringComparer.OrdinalIgnoreCase);
        var neighborhoodReference = string.IsNullOrWhiteSpace(property.District) ? "na localização informada" : $"no {property.District}";
        if (title.Contains("alto padrao")) highlights.Add(("classificação Alto Padrão", $"A classificação Alto Padrão presente {neighborhoodReference} orienta uma apresentação mais sofisticada, sempre respeitando as características efetivamente cadastradas."));
        if (title.Contains("residencia terrea") || title.Contains("casa terrea")) highlights.Add(("residência térrea", "A configuração de residência térrea valoriza a distribuição dos ambientes em um único pavimento."));
        if (title.Contains("sobrado")) highlights.Add(("configuração em pavimentos", "A configuração de sobrado destaca a distribuição dos ambientes em pavimentos distintos."));
        if (title.Contains("condominio fechado")) highlights.Add(("condomínio fechado", hasAmenity("Portaria") || !string.IsNullOrWhiteSpace(property.Condo) ? "A condição de condomínio fechado valoriza a privacidade e a infraestrutura informadas no cadastro." : "O título informa condomínio fechado; os itens de infraestrutura e as regras devem ser confirmados com a equipe."));
        if (title.Contains("piscina")) highlights.Add(("piscina", hasAmenity("Piscina") ? "A piscina integra os diferenciais cadastrados e amplia as possibilidades de lazer." : "O título destaca piscina; a disponibilidade e as condições de uso devem ser confirmadas com a equipe."));
        if (title.Contains("espaco gourmet")) highlights.Add(("espaço gourmet", "O espaço gourmet mencionado no título valoriza os momentos de convivência; os itens que o compõem devem ser confirmados no atendimento."));
        if (title.Contains("mobiliado")) highlights.Add(("ambientes mobiliados", hasAmenity("Mobiliado") ? "Os ambientes mobiliados cadastrados oferecem praticidade para a ocupação." : "O título informa imóvel mobiliado; os móveis e itens efetivamente inclusos devem ser confirmados na negociação."));
        if (title.Contains("lancamento")) highlights.Add(("condição de lançamento", property.Status is "Publicado" or "Disponível" ? "A condição de lançamento informada no título está sujeita à confirmação de vigência e disponibilidade." : "A condição de lançamento mencionada no título deve ser confirmada conforme o status comercial do empreendimento."));
        if (title.Contains("porteira fechada")) highlights.Add(("porteira fechada", "A condição de porteira fechada deve considerar somente os móveis e itens efetivamente inclusos na negociação, a confirmar com a equipe."));
        if (title.Contains("reformado")) highlights.Add(("imóvel reformado", "O título informa que o imóvel foi reformado; os detalhes das melhorias realizadas devem ser confirmados no atendimento."));
        if (title.Contains("terreno")) highlights.Add(("terreno", property.LandArea > 0 ? "As dimensões do terreno estão destacadas nas características do imóvel; as possibilidades construtivas dependem da legislação aplicável." : "O título identifica um terreno; as dimensões e possibilidades construtivas devem ser confirmadas no cadastro e na legislação aplicável."));
        if (title.Contains("comercial")) highlights.Add(("uso comercial", "A comunicação deste anúncio considera a finalidade comercial e as possibilidades de uso do imóvel, sujeitas à confirmação documental."));
        if (title.Contains("venda")) highlights.Add((null, "A comunicação é direcionada à aquisição do imóvel."));
        if (title.Contains("locacao")) highlights.Add((null, "A comunicação é direcionada ao futuro locatário."));
        return highlights;
    }

    private static string Normalize(string value)
    {
        var normalized = value.Normalize(System.Text.NormalizationForm.FormD);
        return new string(normalized.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
    }

    private static string BuildLocationPhrase(Property property, string neighborhood)
    {
        if (string.IsNullOrWhiteSpace(property.District)) return $"em {property.City}";
        if (string.IsNullOrWhiteSpace(property.City) || property.District.Equals(property.City, StringComparison.OrdinalIgnoreCase)) return $"em {neighborhood}";
        return $"no {property.District}, em {property.City}";
    }
}
