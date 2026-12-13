using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PaulaSouza.Models;
using PaulaSouza.Services;
using System.Globalization;

namespace PaulaSouza.Controllers;

// Páginas públicas e captação de leads de visita/proprietário.
public class HomeController(IPropertyRepository repo, AppointmentStorage appointments, OwnerPropertyRequestStorage ownerRequests, CatalogStorage storage, LeadStorage leads, AlertStorage alerts, IWebHostEnvironment environment) : Controller
{
    public IActionResult Index()
    {
        var all = repo.GetAll().Where(x => x.Status == "Publicado").ToList();
        long PhotoQuality(Property property)
        {
            var photo = property.Photos.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(photo)) return 0;
            var relative = photo.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var path = Path.Combine(environment.WebRootPath, relative);
            try { return System.IO.File.Exists(path) ? ImageInspection.PixelCount(System.IO.File.ReadAllBytes(path)) : 0; }
            catch (IOException) { return 0; }
        }
        var catalog = all.OrderByDescending(PhotoQuality).ThenByDescending(x => x.Featured).ToList();
        return View("IndexVisual", new Catalog(catalog.Where(x => x.Featured).ToList(), catalog));
    }
    [Route("imoveis")]
    public IActionResult Search(string? purpose, string? type, string? location, string? city, string? code, decimal? min, decimal? max, int? bedrooms, string? sort)
    {
        var all = repo.GetAll().Where(x => x.Status == "Publicado").ToList(); IEnumerable<Property> q = all;
        bool Match(string a, string b) => CultureInfo.GetCultureInfo("pt-BR").CompareInfo.IndexOf(a, b, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        if (!string.IsNullOrWhiteSpace(purpose)) q = q.Where(x => x.Purpose == purpose || x.AdditionalPurpose == purpose);
        if (!string.IsNullOrWhiteSpace(type)) q = q.Where(x => x.Type == type);
        if (!string.IsNullOrWhiteSpace(location)) q = q.Where(x => Match($"{x.City} {x.District} {x.Region} {x.Condo}", location.Trim()));
        if (!string.IsNullOrWhiteSpace(city)) q = q.Where(x => Match(x.City, city.Trim()) && Match(city.Trim(), x.City));
        if (!string.IsNullOrWhiteSpace(code)) q = q.Where(x => Match(x.Code, code.Trim()));
        decimal PriceFor(Property p) => purpose == "Locação" && p.AdditionalPurpose == "Locação" ? p.RentPrice ?? 0 : p.Price;
        if (min.HasValue) q = q.Where(x => PriceFor(x) > 0 && PriceFor(x) >= min.Value);
        if (max.HasValue) q = q.Where(x => PriceFor(x) > 0 && PriceFor(x) <= max.Value);
        if (bedrooms.HasValue) q = q.Where(x => x.Bedrooms >= bedrooms.Value);
        q = sort switch { "price" => q.OrderBy(x => PriceFor(x) == 0).ThenBy(x => PriceFor(x)), "price-desc" => q.OrderByDescending(x => PriceFor(x)), _ => q.OrderByDescending(x => x.Featured) };
        return View(new Catalog(q.ToList(), all, purpose ?? "", type ?? "", location ?? "", code ?? "", min, max, bedrooms, sort ?? ""));
    }
    [Route("comparar")]
    public IActionResult Compare(string? codes)
    {
        var selected = (codes ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();
        var all = repo.GetAll().Where(x => x.Status == "Publicado").ToList();
        var items = selected.Length > 0 ? all.Where(x => selected.Contains(x.Code, StringComparer.OrdinalIgnoreCase)).ToList() : all.Take(60).ToList();
        return View(new CompareCatalog(items, selected.Length > 0));
    }
    [Route("imovel/{id}")] public IActionResult Detail(string id) { var p = repo.GetAll().FirstOrDefault(x => x.Status == "Publicado" && x.Code.Equals(id, StringComparison.OrdinalIgnoreCase)); if (p is null) return NotFound(); var consented = Request.Cookies.TryGetValue("paula_cookie_consent_v7", out var consent) && consent == "analytics"; var cookie = $"viewed_{p.Code}"; var unique = consented && !Request.Cookies.ContainsKey(cookie); if (consented) repo.RegisterView(p.Code, unique); if (unique) Response.Cookies.Append(cookie, "1", new CookieOptions { MaxAge = TimeSpan.FromDays(30), HttpOnly = true, Secure = !environment.IsDevelopment(), SameSite = SameSiteMode.Lax }); return View(p with { ViewCount = p.ViewCount + (consented ? 1 : 0), UniqueViewerCount = p.UniqueViewerCount + (unique ? 1 : 0) }); }
    [HttpPost("imovel/{id}/agendar"), ValidateAntiForgeryToken, EnableRateLimiting("public-form")]
    public IActionResult Schedule(string id, string? name, string? email, string? phone, DateTime date, string? time)
    {
        var p = repo.GetAll().FirstOrDefault(x => x.Status == "Publicado" && x.Code.Equals(id, StringComparison.OrdinalIgnoreCase)); if (p is null) return NotFound(); if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone) || name.Length > 120 || phone.Length > 30 || (email?.Length ?? 0) > 180 || (time?.Length ?? 0) > 20 || (!string.IsNullOrWhiteSpace(email) && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email)) || date.Date < DateTime.Today) return RedirectToAction(nameof(Detail), new { id });
        var a = new Appointment(p.Code, p.Title, name.Trim(), email?.Trim() ?? "", phone.Trim(), date.Date, time?.Trim() ?? "", DateTime.UtcNow); appointments.Add(a); leads.Add(new Lead { Name = a.Name, Email = a.Email, Phone = a.Phone, Source = "Agendamento de visita", PropertyCode = p.Code, PropertyTitle = p.Title, Message = $"Visita solicitada para {a.Date:dd/MM/yyyy} às {a.Time}." });
        TempData["ScheduleSuccess"] = $"Sua solicitação de visita para {p.Title} foi registrada com sucesso. A imobiliária analisará o pedido e entrará em contato para confirmar o atendimento.";
        return RedirectToAction(nameof(Detail), new { id });
    }
    [HttpGet("anunciar-imovel"), AllowAnonymous] public IActionResult OwnerListing() => RedirectToAction("Login", "Owner");
    [HttpGet("proprietario/formulario"), Authorize(Roles = "Owner")]
    public IActionResult OwnerForm()
    {
        var review = ownerRequests.GetAll().Where(x => string.Equals(x.OwnerEmail, User.Identity!.Name, StringComparison.OrdinalIgnoreCase) && x.ShowReviewNoteToOwner).OrderByDescending(x => x.ReviewedAt).FirstOrDefault();
        ViewBag.OwnerReviewStatus = review?.Status;
        ViewBag.OwnerReviewNote = review?.ReviewNote;
        var knownProperties = repo.GetAll().Where(x => x.Status == "Publicado").ToList();
        var ownerProperties = knownProperties.Where(x => string.Equals(x.OwnerEmail, User.Identity!.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        ViewBag.CondoOptions = knownProperties.Select(x => x.Condo).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        ViewBag.StreetOptions = knownProperties.Select(x => x.Extra.GetValueOrDefault("street")).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        ViewBag.OwnerOptions = ownerProperties.Select(x => x.OwnerName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        ViewBag.OwnerHistory = ownerProperties.Where(x => !string.IsNullOrWhiteSpace(x.OwnerName)).GroupBy(x => x.OwnerName, StringComparer.OrdinalIgnoreCase).Select(x => x.OrderByDescending(p => p.SourceUpdatedAt).First()).ToList();
        return View("OwnerListing", new OwnerPropertyRequest());
    }
    [HttpPost("proprietario/formulario"), Authorize(Roles = "Owner"), ValidateAntiForgeryToken, EnableRateLimiting("public-form"), RequestSizeLimit(52_428_800)] public async Task<IActionResult> OwnerListing(OwnerPropertyRequest form, bool consent)
    {
        if (!consent) ModelState.AddModelError("", "Autorize o uso dos dados para enviar a solicitação.");
        if (form.Images.Count > 10 || form.Images.Any(f => f.Length > 5_242_880 || f.Length == 0)) ModelState.AddModelError("Images", "Envie até 10 imagens de até 5 MB cada.");
        var buffers = new List<(byte[] Data, string Ext)>();
        foreach (var file in form.Images.Take(10)) { using var ms = new MemoryStream(); await file.CopyToAsync(ms); var data = ms.ToArray(); var ext = ImageInspection.AllowedExtension(data); if (ext is null) ModelState.AddModelError("Images", "Use imagens JPEG ou PNG válidas."); else buffers.Add((data, ext)); }
        if (!ModelState.IsValid) { ViewBag.CondoOptions = repo.GetAll().Select(x => x.Condo).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(); ViewBag.OwnerOptions = repo.GetAll().Select(x => x.OwnerName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(); return View("OwnerListing", form); }
        var photos = new List<string>(); Directory.CreateDirectory(storage.UploadsPath);
        foreach (var (data, ext) in buffers) { var name = "owner-" + Guid.NewGuid().ToString("N") + ext; await System.IO.File.WriteAllBytesAsync(Path.Combine(storage.UploadsPath, name), data); photos.Add("/uploads/" + name); }
        form.OwnerName = form.OwnerName.Trim(); form.OwnerPhone = form.OwnerPhone.Trim(); form.OwnerEmail = form.OwnerEmail.Trim(); form.Title = form.Title.Trim(); form.Description = form.Description.Trim(); form.Photos = photos.ToArray(); form.Images = [];
        ownerRequests.Add(form); leads.Add(new Lead { Name = form.OwnerName, Email = form.OwnerEmail, Phone = form.OwnerPhone, Source = "Formulário de proprietário", PropertyTitle = form.Title, Message = $"Imóvel para {form.Purpose} em {form.District}, {form.City}." }); TempData["OwnerSuccess"] = "Recebemos os dados do seu imóvel. Nossa equipe fará a conferência e entrará em contato."; return RedirectToAction(nameof(OwnerForm));
    }
    [Route("contato")] public IActionResult Contact() => View();
    [Route("financiamento")] public IActionResult Financing() => View();
    [HttpGet("alertas")] public IActionResult Alerts() => View();
    [HttpPost("alertas"), ValidateAntiForgeryToken, EnableRateLimiting("public-form")]
    public IActionResult SubscribeAlert(string email, string? purpose, string? type, string? location, decimal? maxPrice, int? bedrooms)
    { if (string.IsNullOrWhiteSpace(email) || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email) || email.Length > 180) return View("Alerts"); alerts.Add(new PropertyAlert { Email = email.Trim(), Purpose = purpose?.Trim() ?? "", Type = type?.Trim() ?? "", Location = location?.Trim() ?? "", MaxPrice = maxPrice, Bedrooms = bedrooms }); return View("Alerts", true); }
    [Route("privacidade")] public IActionResult Privacy() => View();
    [Route("termos")] public IActionResult Terms() => View();
    [Route("erro")] public IActionResult Error() => StatusCode(500, "Ocorreu um problema ao processar a solicitação.");
}
