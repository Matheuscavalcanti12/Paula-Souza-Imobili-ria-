using System.ComponentModel.DataAnnotations;

namespace PaulaSouza.Models;

// Solicitação pública de anúncio; permanece pendente até a conferência administrativa.
public sealed class OwnerPropertyRequest
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    // Decisão administrativa sobre a solicitação recebida do proprietário.
    public string Status { get; set; } = "Pendente";
    public DateTime? ReviewedAt { get; set; }
    public string ReviewNote { get; set; } = "";
    public bool ShowReviewNoteToOwner { get; set; }
    public string[] Photos { get; set; } = [];
    [Required, StringLength(120)] public string OwnerName { get; set; } = "";
    [Required, Phone, StringLength(30)] public string OwnerPhone { get; set; } = "";
    [Required, EmailAddress, StringLength(180)] public string OwnerEmail { get; set; } = "";
    [Required, RegularExpression("Venda|Locação")] public string Purpose { get; set; } = "Venda";
    [Required, StringLength(120)] public string Title { get; set; } = "";
    [Required, StringLength(60)] public string Type { get; set; } = "Casa";
    [Required, StringLength(80)] public string City { get; set; } = "Bauru";
    [Required, StringLength(100)] public string District { get; set; } = "";
    [StringLength(100)] public string Region { get; set; } = "";
    [StringLength(120)] public string Condo { get; set; } = "";
    [StringLength(240)] public string ExactAddress { get; set; } = "";
    [Range(0, 1000000000)] public decimal Price { get; set; }
    [Range(0, 100000000)] public double Area { get; set; }
    [Range(0, 100000000)] public double? LandArea { get; set; }
    [Range(0, 1000)] public int Bedrooms { get; set; }
    [Range(0, 1000)] public int Suites { get; set; }
    [Range(0, 1000)] public int Bathrooms { get; set; }
    [Range(-1, 1000)] public int Parking { get; set; }
    [Range(0, 100000000)] public decimal? CondoFee { get; set; }
    [Range(0, 100000000)] public decimal? PropertyTax { get; set; }
    [Required, StringLength(5000)] public string Description { get; set; } = "";
    public List<IFormFile> Images { get; set; } = [];
}
