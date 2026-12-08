namespace PaulaSouza.Models;
// Representa um imóvel persistido no JSON e exibido no site; fotos guardam caminhos locais.
public record Property(string Code,string Title,string Purpose,string Type,string City,string District,string Region,string Condo,decimal Price,double Area,int Bedrooms,int Bathrooms,int Parking,string Description,string[] Photos,bool Featured, string SourceUrl = "") {
 public string Status { get; init; } = "Publicado";
 public int Suites { get; init; }
 public double? LandArea { get; init; }
 public decimal? CondoFee { get; init; }
 public decimal? PropertyTax { get; init; }
 public string AdditionalPurpose { get; init; } = "";
 public decimal? RentPrice { get; init; }
 public string[] Amenities { get; init; } = [];
 public string SourceUpdatedAt { get; init; } = "";
 public string PropertyTaxPeriod { get; init; } = "MONTHLY";
 public string CondoDescription { get; init; } = "";
 public string VideoUrl { get; init; } = "";
 // Dados privados do proprietário: nunca são renderizados nas páginas públicas.
 public string OwnerName { get; init; } = "";
 public string OwnerPhone { get; init; } = "";
 public string OwnerEmail { get; init; } = "";
 public string ExactAddress { get; init; } = "";
 public Dictionary<string,string> Extra { get; init; } = [];
 // Métricas persistidas para os relatórios mensais do proprietário.
 public int ViewCount { get; init; }
 public int UniqueViewerCount { get; init; }
 public DateTime? LastMonthlyReportAt { get; init; }
}
// Reúne os resultados e filtros necessários às páginas de busca e inicial.
public record Catalog(IReadOnlyList<Property> Items,IReadOnlyList<Property> All,string Purpose="",string Type="",string Location="",string Code="",decimal? Min=null,decimal? Max=null,int? Bedrooms=null,string Sort="");
public record CompareCatalog(IReadOnlyList<Property> Items, bool HasSelection);
