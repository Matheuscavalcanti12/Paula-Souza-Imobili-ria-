using System.ComponentModel.DataAnnotations;

namespace PaulaSouza.Data;

/// <summary>Campos autorizados para exibição pública de um imóvel publicado.</summary>
public sealed record PublicPropertyResponse(
    string Code, string Title, string Purpose, string Type, string City, string District,
    string Region, string Condo, decimal Price, double Area, int Bedrooms, int Suites,
    int Bathrooms, int Parking, decimal? RentPrice, decimal? LandArea, decimal? CondoFee,
    decimal? PropertyTax, string PropertyTaxPeriod, string Description, string? CondoDescription,
    string? VideoUrl, bool Featured, IReadOnlyList<string> Photos, IReadOnlyList<string> Amenities);

/// <summary>Campos administrativos completos de um imóvel.</summary>
public sealed record AdminPropertyResponse(
    string Code, string Title, string Purpose, string Type, string City, string District,
    string Region, string Condo, decimal Price, double Area, int Bedrooms, int Suites,
    int Bathrooms, int Parking, decimal? RentPrice, decimal? LandArea, decimal? CondoFee,
    decimal? PropertyTax, string PropertyTaxPeriod, string Description, string? CondoDescription,
    string? VideoUrl, string Status, bool Featured, string? SourceUrl, string? SourceUpdatedAt,
    string? OwnerName, string? OwnerPhone, string? OwnerEmail, string? ExactAddress,
    int ViewCount, int UniqueViewerCount, IReadOnlyList<string> Photos, IReadOnlyList<string> Amenities);

/// <summary>Filtros opcionais para consulta dos imóveis.</summary>
public sealed record PropertyQuery(string? Purpose, string? Type, string? City, string? District, string? Code, decimal? MinPrice, decimal? MaxPrice, int? Bedrooms, int Page = 1, int PageSize = 50);

/// <summary>Lista pública paginada de imóveis.</summary>
public sealed record PublicPropertyListResponse(IReadOnlyList<PublicPropertyResponse> Items, int Page, int PageSize, int Total);

/// <summary>Payload administrativo para criar ou atualizar um imóvel.</summary>
public sealed record AdminPropertyRequest
{
    [Required, MaxLength(40)] public required string Code { get; init; }
    [Required, MaxLength(120)] public required string Title { get; init; }
    [Required, MaxLength(20)] public required string Purpose { get; init; }
    [Required, MaxLength(60)] public required string Type { get; init; }
    [Required, MaxLength(80)] public required string City { get; init; }
    [Required, MaxLength(100)] public required string District { get; init; }
    [MaxLength(100)] public string Region { get; init; } = "";
    [MaxLength(120)] public string Condo { get; init; } = "";
    [Range(0, 9999999999999.99)] public decimal Price { get; init; }
    [Range(0, 9999999999999.99)] public double Area { get; init; }
    [Range(0, int.MaxValue)] public int Bedrooms { get; init; }
    [Range(0, int.MaxValue)] public int Suites { get; init; }
    [Range(0, int.MaxValue)] public int Bathrooms { get; init; }
    [Range(0, int.MaxValue)] public int Parking { get; init; }
    public decimal? RentPrice { get; init; }
    public decimal? LandArea { get; init; }
    public decimal? CondoFee { get; init; }
    public decimal? PropertyTax { get; init; }
    public string PropertyTaxPeriod { get; init; } = "MONTHLY";
    [Required, MaxLength(5000)] public required string Description { get; init; }
    [MaxLength(5000)] public string? CondoDescription { get; init; }
    [MaxLength(500)] public string? VideoUrl { get; init; }
    [Required, RegularExpression("Publicado|Rascunho|Provisório|Disponível|Vendido|Alugado|Reservado|Inativo")] public string Status { get; init; } = "Rascunho";
    public bool Featured { get; init; }
    public string? SourceUrl { get; init; }
    public string? SourceUpdatedAt { get; init; }
    [MaxLength(120)] public string? OwnerName { get; init; }
    [MaxLength(30)] public string? OwnerPhone { get; init; }
    [MaxLength(180), EmailAddress] public string? OwnerEmail { get; init; }
    [MaxLength(240)] public string? ExactAddress { get; init; }
    public IReadOnlyList<string> Photos { get; init; } = [];
    public IReadOnlyList<string> Amenities { get; init; } = [];
}

/// <summary>Credenciais para autenticação local.</summary>
public sealed record LoginRequest
{
    [Required, EmailAddress] public required string Username { get; init; }
    [Required] public required string Password { get; init; }
}

/// <summary>Resultado da autenticação.</summary>
public sealed record LoginResponse(string UserId, string Username, IReadOnlyList<string> Roles);
