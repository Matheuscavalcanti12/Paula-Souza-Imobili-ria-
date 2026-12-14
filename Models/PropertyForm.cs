using System.ComponentModel.DataAnnotations;
namespace PaulaSouza.Models;
// Dados e regras de validação enviados pelo formulário administrativo.
public class PropertyForm {
 [StringLength(40), RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage="Use apenas letras, números, hífen e sublinhado.")] public string Code {get;set;}="";
 [Required, StringLength(120)] public string Title {get;set;}="";
 [Required, RegularExpression("Venda|Locação|Venda e Locação")] public string Purpose {get;set;}="Venda";
 [Required, StringLength(60)] public string Type {get;set;}="Casa";
 [Required, StringLength(80)] public string City {get;set;}="Bauru";
 [Required, StringLength(100)] public string District {get;set;}="";
 [StringLength(100)] public string? Region {get;set;}
 [StringLength(120)] public string? Condo {get;set;}
 [Range(0, 1000000000)] public decimal Price {get;set;}
 [Range(0, 100000000)] public double Area {get;set;}
 [Range(0, 100000000)] public double? TotalArea {get;set;}
 [Range(0, 100000000)] public double? LandArea {get;set;}
 [Range(0, 1000)] public int Bedrooms {get;set;}
 [Range(0, 1000)] public int Suites {get;set;}
 [Range(0, 1000)] public int Bathrooms {get;set;}
 [Range(-1, 1000)] public int Parking {get;set;}
 [Range(0, 100000000)] public decimal? CondoFee {get;set;}
 [Range(0, 100000000)] public decimal? PropertyTax {get;set;}
 [Required, StringLength(5000)] public string Description {get;set;}="";
 [Required, RegularExpression("Provisório|Rascunho|Publicado|Disponível|Vendido|Alugado|Reservado|Inativo")] public string Status {get;set;}="Rascunho";
 public bool Featured {get;set;}
 public bool AlsoForRent {get;set;}
 [Range(0, 1000000000)] public decimal? RentPrice {get;set;}
 public List<IFormFile> Images {get;set;}=[];
 public string[] Photos {get;set;}=[];
 public int CoverPhotoIndex {get;set;}
 [StringLength(120)] public string? OwnerName {get;set;}
 [Phone, StringLength(30)] public string? OwnerPhone {get;set;}
 [EmailAddress, StringLength(180)] public string? OwnerEmail {get;set;}
 [StringLength(240)] public string? ExactAddress {get;set;}
 [StringLength(12)] public string? PostalCode {get;set;}
 [StringLength(2)] public string? State {get;set;}
 [StringLength(160)] public string? Street {get;set;}
 [StringLength(20)] public string? Number {get;set;}
 [StringLength(120)] public string? Complement {get;set;}
 [Url, StringLength(500)] public string? MapUrl {get;set;}
 [Range(0, 200)] public int? Floor {get;set;}
 [Range(0, 100000)] public int? UnitCount {get;set;}
 public bool AcceptsFinancing {get;set;}
 public bool AcceptsPet {get;set;}
 public bool Exchange {get;set;}
 public bool PublishToPortals {get;set;}
 public bool OnSiteSign {get;set;}
 [StringLength(120)] public string? Broker {get;set;}
 [StringLength(120)] public string? Capturer {get;set;}
 [StringLength(40)] public string? KeyLocation {get;set;}
 public List<string> Amenities {get;set;}=[];
 // Preenche o formulário ao editar um imóvel já existente.
 public static PropertyForm From(Property p){ var e=p.Extra; return new(){Code=p.Code,Title=p.Title,Purpose=p.AdditionalPurpose=="Locação"?"Venda e Locação":p.Purpose,Type=p.Type,City=p.City,District=p.District,Region=p.Region,Condo=p.Condo,Price=p.Price,Area=p.Area,LandArea=p.LandArea,Bedrooms=p.Bedrooms,Suites=p.Suites,Bathrooms=p.Bathrooms,Parking=p.Parking,CondoFee=p.CondoFee,PropertyTax=p.PropertyTax,Description=p.Description,Status=p.Status,Featured=p.Featured,AlsoForRent=p.AdditionalPurpose=="Locação",RentPrice=p.RentPrice,PostalCode=e.GetValueOrDefault("postalCode"),State=e.GetValueOrDefault("state"),Street=e.GetValueOrDefault("street"),Number=e.GetValueOrDefault("number"),Complement=e.GetValueOrDefault("complement"),MapUrl=e.GetValueOrDefault("mapUrl"),Floor=int.TryParse(e.GetValueOrDefault("floor"),out var floor)?floor:null,UnitCount=int.TryParse(e.GetValueOrDefault("unitCount"),out var units)?units:null,AcceptsFinancing=e.GetValueOrDefault("acceptsFinancing")=="true",AcceptsPet=e.GetValueOrDefault("acceptsPet")=="true",Exchange=e.GetValueOrDefault("exchange")=="true",PublishToPortals=e.GetValueOrDefault("publishToPortals")=="true",OnSiteSign=e.GetValueOrDefault("onSiteSign")=="true",Broker=e.GetValueOrDefault("broker"),Capturer=e.GetValueOrDefault("capturer"),KeyLocation=e.GetValueOrDefault("keyLocation"),Amenities=p.Amenities.ToList()}; }
}
