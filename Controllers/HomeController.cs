using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PaulaSouza.Models;
using PaulaSouza.Services;
using System.Globalization;
using Microsoft.Extensions.Caching.Memory;

namespace PaulaSouza.Controllers;

// Páginas públicas e captação de leads de visita/proprietário.
public class HomeController(IPropertyRepository repo, AppointmentStorage appointments, OwnerPropertyRequestStorage ownerRequests, IObjectStorage objectStorage, LeadStorage leads, VisitCaptureStorage visits, AlertStorage alerts, IWebHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var all = (await repo.SearchPublishedAsync(new PropertyCatalogQuery(), ct)).ToList();
        if (objectStorage is S3CompatibleObjectStorage)
        {
            // A vitrine usa os 12 primeiros imóveis. Nunca substituir a capa por outra foto.
            var cache = HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
            var covers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in all)
            {
                if (property.Photos.FirstOrDefault() is not { } photo ||
                    !photo.StartsWith("/uploads/", StringComparison.Ordinal)) continue;
                var available = await cache.GetOrCreateAsync("cover:" + photo, async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
                    var name = photo["/uploads/".Length..];
                    return await objectStorage.ExistsAsync(photo.TrimStart('/'), ct) ||
                        (!name.Contains('/') && await objectStorage.ExistsAsync(name, ct));
                });
                if (available) covers.Add(property.Code);
                if (covers.Count == 12) break;
            }
            var ranked = all.OrderByDescending(p => covers.Contains(p.Code)).ToList();
            return View("IndexVisual", new Catalog(ranked.Where(p => p.Featured).ToList(), ranked));
        }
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
    public async Task<IActionResult> Search(string? purpose, string? type, string? location, string? city, string? code, decimal? min, decimal? max, int? bedrooms, string? sort, CancellationToken ct = default)
    {
        var query = new PropertyCatalogQuery(purpose, type, location, city, code, min, max, bedrooms, sort);
        var items = (await repo.SearchPublishedAsync(query, ct)).ToList();
        var all = string.IsNullOrWhiteSpace(purpose) && string.IsNullOrWhiteSpace(type) && string.IsNullOrWhiteSpace(location) && string.IsNullOrWhiteSpace(city) && string.IsNullOrWhiteSpace(code) && min is null && max is null && bedrooms is null && string.IsNullOrWhiteSpace(sort)
            ? items
            : (await repo.SearchPublishedAsync(new PropertyCatalogQuery(), ct)).ToList();
        return View(new Catalog(items, all, purpose ?? "", type ?? "", location ?? "", code ?? "", min, max, bedrooms, sort ?? ""));
    }
    [Route("comparar")]
    public async Task<IActionResult> Compare(string? codes, CancellationToken ct)
    {
        var selected = (codes ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();
        var all = (await repo.SearchPublishedAsync(new PropertyCatalogQuery(), ct)).ToList();
        var items = selected.Length > 0 ? (await repo.SearchPublishedAsync(new PropertyCatalogQuery(Codes: selected), ct)).ToList() : all.Take(60).ToList();
        return View(new CompareCatalog(items, selected.Length > 0));
    }
    [Route("imovel/{id}")] public async Task<IActionResult> Detail(string id, CancellationToken ct) { var p = await repo.GetPublishedAsync(id, ct); if (p is null) return NotFound(); var consented = Request.Cookies.TryGetValue("paula_cookie_consent_v7", out var consent) && consent == "analytics"; var cookie = $"viewed_{p.Code}"; var unique = consented && !Request.Cookies.ContainsKey(cookie); if (consented) repo.RegisterView(p.Code, unique); if (unique) Response.Cookies.Append(cookie, "1", new CookieOptions { MaxAge = TimeSpan.FromDays(30), HttpOnly = true, Secure = !environment.IsDevelopment(), SameSite = SameSiteMode.Lax }); return View(p with { ViewCount = p.ViewCount + (consented ? 1 : 0), UniqueViewerCount = p.UniqueViewerCount + (unique ? 1 : 0) }); }
    [HttpPost("imovel/{id}/agendar"), ValidateAntiForgeryToken, EnableRateLimiting("public-form")]
    public async Task<IActionResult> Schedule(string id, string? name, string? email, string? phone, DateTime date, string? time, CancellationToken ct)
    {
        var p = await repo.GetPublishedAsync(id, ct); if (p is null) return NotFound(); if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone) || name.Length > 120 || phone.Length > 30 || (email?.Length ?? 0) > 180 || (time?.Length ?? 0) > 20 || (!string.IsNullOrWhiteSpace(email) && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email)) || date.Date < DateTime.Today) return RedirectToAction(nameof(Detail), new { id });
        var a = new Appointment(p.Code, p.Title, name.Trim(), email?.Trim() ?? "", phone.Trim(), date.Date, time?.Trim() ?? "", DateTime.UtcNow); var lead = new Lead { Name = a.Name, Email = a.Email, Phone = a.Phone, Source = "Agendamento de visita", PropertyCode = p.Code, PropertyTitle = p.Title, Message = $"Visita solicitada para {a.Date:dd/MM/yyyy} às {a.Time}." }; visits.Add(a, lead);
        TempData["ScheduleSuccess"] = $"Sua solicitação de visita para {p.Title} foi registrada com sucesso. A imobiliária analisará o pedido e entrará em contato para confirmar o atendimento.";
        return RedirectToAction(nameof(Detail), new { id });
    }
    [HttpGet("anunciar-imovel"), AllowAnonymous] public IActionResult OwnerListing() => RedirectToAction("Login", "Owner");
    [HttpGet("proprietario/formulario"), Authorize(Roles = "Owner")]
    public async Task<IActionResult> OwnerForm(CancellationToken ct)
    {
        var review = ownerRequests.GetAll().Where(x => string.Equals(x.OwnerEmail, User.Identity!.Name, StringComparison.OrdinalIgnoreCase) && x.ShowReviewNoteToOwner).OrderByDescending(x => x.ReviewedAt).FirstOrDefault();
        ViewBag.OwnerReviewStatus = review?.Status;
        ViewBag.OwnerReviewNote = review?.ReviewNote;
        var knownProperties = (await repo.SearchPublishedAsync(new PropertyCatalogQuery(), ct)).ToList();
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
        if (!ModelState.IsValid) { var knownProperties = (await repo.SearchPublishedAsync(new PropertyCatalogQuery(), HttpContext.RequestAborted)).ToList(); ViewBag.CondoOptions = knownProperties.Select(x => x.Condo).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(); ViewBag.OwnerOptions = knownProperties.Select(x => x.OwnerName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList(); return View("OwnerListing", form); }
         var photos = new List<string>();
         foreach (var (data, ext) in buffers) { var name = "owner-" + Guid.NewGuid().ToString("N") + ext; await using var input = new MemoryStream(data, writable:false); var stored = await objectStorage.PutAsync(name, input, ext == ".png" ? "image/png" : "image/jpeg", data.Length, HttpContext.RequestAborted); photos.Add(objectStorage.ResolveUrl(stored.StorageKey)); }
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
