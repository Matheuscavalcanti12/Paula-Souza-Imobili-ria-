using System.ComponentModel.DataAnnotations;
namespace PaulaSouza.Models;
// Dados e regras de validação enviados pelo formulário administrativo.
public class PropertyForm {
 [Required, StringLength(40), RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage="Use apenas letras, números, hífen e sublinhado.")] public string Code {get;set;}="";
 [Required, StringLength(120)] public string Title {get;set;}="";
 [Required, RegularExpression("Venda|Locação")] public string Purpose {get;set;}="Venda";
 [Required, StringLength(60)] public string Type {get;set;}="Casa";
 [Required, StringLength(80)] public string City {get;set;}="Bauru";
 [Required, StringLength(100)] public string District {get;set;}="";
 [StringLength(100)] public string? Region {get;set;}
 [StringLength(120)] public string? Condo {get;set;}
 [Range(0, 1000000000)] public decimal Price {get;set;}
 [Range(0, 100000000)] public double Area {get;set;}
 [Range(0, 100000000)] public double? LandArea {get;set;}
 [Range(0, 1000)] public int Bedrooms {get;set;}
 [Range(0, 1000)] public int Suites {get;set;}
 [Range(0, 1000)] public int Bathrooms {get;set;}
 [Range(-1, 1000)] public int Parking {get;set;}
 [Range(0, 100000000)] public decimal? CondoFee {get;set;}
 [Range(0, 100000000)] public decimal? PropertyTax {get;set;}
 [Required, StringLength(5000)] public string Description {get;set;}="";
 [Required, RegularExpression("Publicado|Rascunho")] public string Status {get;set;}="Rascunho";
 public bool Featured {get;set;}
 public bool AlsoForRent {get;set;}
 [Range(0, 1000000000)] public decimal? RentPrice {get;set;}
 public List<IFormFile> Images {get;set;}=[];
 [StringLength(120)] public string? OwnerName {get;set;}
 [Phone, StringLength(30)] public string? OwnerPhone {get;set;}
 [EmailAddress, StringLength(180)] public string? OwnerEmail {get;set;}
 [StringLength(240)] public string? ExactAddress {get;set;}
 // Preenche o formulário ao editar um imóvel já existente.
 public static PropertyForm From(Property p)=>new(){Code=p.Code,Title=p.Title,Purpose=p.Purpose,Type=p.Type,City=p.City,District=p.District,Region=p.Region,Condo=p.Condo,Price=p.Price,Area=p.Area,LandArea=p.LandArea,Bedrooms=p.Bedrooms,Suites=p.Suites,Bathrooms=p.Bathrooms,Parking=p.Parking,CondoFee=p.CondoFee,PropertyTax=p.PropertyTax,Description=p.Description,Status=p.Status,Featured=p.Featured,AlsoForRent=p.AdditionalPurpose=="Locação",RentPrice=p.RentPrice};
}
