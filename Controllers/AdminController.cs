using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PaulaSouza.Models;
using PaulaSouza.Services;
using System.Security.Claims;

// Controla o acesso restrito, a listagem e o cadastro de imóveis.
[Route("admin")]
public class AdminController(IPropertyRepository repo, AppointmentStorage appointments, OwnerPropertyRequestStorage ownerRequests, LeadStorage leads, PropertyHistoryStorage history, IDatabaseUserAccountService accounts, IObjectStorage objectStorage, ILogger<AdminController> logger, ConsentStorage consents) : Controller {
 private static readonly PasswordHasher<string> Hasher = new();
 private static readonly string DummyHash = Hasher.HashPassword("admin", Guid.NewGuid().ToString("N"));
 [HttpGet("login"), AllowAnonymous] public IActionResult Login()=>View();
 [HttpPost("login"), AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("login")]
 public async Task<IActionResult> Login(string username,string password,bool termsAccepted = false,bool privacyAccepted = false) {
  if (!termsAccepted || !privacyAccepted) { ModelState.AddModelError("consent", "É obrigatório ler e aceitar os Termos de Uso e a Política de Privacidade para entrar."); return View(); }
  // A conta e o hash são consultados no PostgreSQL.
  if ((username?.Length ?? 0)>100 || (password?.Length ?? 0)>1024) { ModelState.AddModelError("", "Usuário ou senha inválidos."); return View(); }
  var valid=await accounts.VerifyAsync(username ?? "", password ?? "", "Admin", HttpContext.RequestAborted);
  if(!valid) { logger.LogWarning("Tentativa de autenticação administrativa recusada."); ModelState.AddModelError("", "Usuário ou senha inválidos."); return View(); }
  await consents.RecordIfNeededAsync(username!, "Admin", HttpContext.RequestAborted);
  var identity=new ClaimsIdentity(new[]{new Claim(ClaimTypes.Name,username!),new Claim(ClaimTypes.Role,"Admin")},CookieAuthenticationDefaults.AuthenticationScheme);
  await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(identity)); logger.LogInformation("Sessão administrativa iniciada."); return RedirectToAction(nameof(Index));
 }
 [HttpPost("sair"), Authorize(Roles="Admin"), ValidateAntiForgeryToken] public async Task<IActionResult> Logout(){await HttpContext.SignOutAsync();return RedirectToAction("Index","Home");}
  [HttpGet(""), Authorize(Roles="Admin")] public IActionResult Index(string? status, string? search, int page = 1){var all=repo.GetAll().ToList();var filter=status is "Rascunho" or "Publicado"?status:null;var query=search?.Trim()??"";const int pageSize=25;page=Math.Max(1,page);var visible=(filter is null?all:all.Where(x=>x.Status==filter).ToList()).Where(x=>string.IsNullOrWhiteSpace(query)||x.Code.Contains(query,StringComparison.OrdinalIgnoreCase)||x.Title.Contains(query,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x.Title).ToList();ViewBag.Appointments=appointments.GetAll().OrderByDescending(x=>x.Date).ToList();ViewBag.OwnerRequests=ownerRequests.GetAll();ViewBag.TotalCount=all.Count;ViewBag.PublishedCount=all.Count(x=>x.Status=="Publicado");ViewBag.DraftCount=all.Count(x=>x.Status=="Rascunho");ViewBag.LeadCount=leads.GetAll().Count;ViewBag.StatusFilter=filter;ViewBag.Search=query;ViewBag.Page=page;ViewBag.PageSize=pageSize;ViewBag.PageCount=Math.Max(1,(int)Math.Ceiling(visible.Count/(double)pageSize));return View("IndexSearch",visible.Skip((page-1)*pageSize).Take(pageSize).ToList());}
 private void PrepareForm(PropertyForm form){ var all=repo.GetAll(); ViewBag.CondoOptions=all.Select(x=>x.Condo).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToList(); ViewBag.StreetOptions=all.Select(x=>x.Extra.GetValueOrDefault("street")).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToList(); ViewBag.OwnerOptions=all.Select(x=>x.OwnerName).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToList(); ViewBag.OwnerHistory=all.Where(x=>!string.IsNullOrWhiteSpace(x.OwnerName)).GroupBy(x=>x.OwnerName,StringComparer.OrdinalIgnoreCase).Select(x=>x.OrderByDescending(p=>p.SourceUpdatedAt).First()).ToList(); }
 private string GeneratePropertyCode(string type){ var prefix=type.Trim().ToLowerInvariant() switch { var value when value.Contains("apartamento") => "AP", var value when value.Contains("casa") => "CA", var value when value.Contains("sobrado") => "SO", var value when value.Contains("sítio") || value.Contains("sitio") => "SI", var value when value.Contains("terreno") => "TE", var value when value.Contains("sala") => "SA", var value when value.Contains("comercial") => "CO", var value when value.Contains("chácara") || value.Contains("chacara") => "CH", _ => "IM" }; var existing=repo.GetAll().Select(x=>x.Code).ToHashSet(StringComparer.OrdinalIgnoreCase); string code; do { code=$"{prefix}-{Random.Shared.Next(100000,999999)}"; } while(existing.Contains(code)); return code; }
  [HttpGet("novo"), Authorize(Roles="Admin")] public IActionResult Create(){var form=new PropertyForm();PrepareForm(form);return View("Form",form);}
 [HttpGet("proprietarios"), Authorize(Roles="Admin")] public IActionResult OwnerRequests()=>View(ownerRequests.GetAll());
 [HttpPost("proprietarios/{id}/status"), Authorize(Roles="Admin"), ValidateAntiForgeryToken]
 public IActionResult OwnerRequestStatus(string id, string status, string? note, bool showNoteToOwner)
 {
  if (!ownerRequests.UpdateStatus(id, status, note ?? "", showNoteToOwner)) return NotFound();
  if (status == "Aceita")
  {
   var request = ownerRequests.GetAll().First(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
   var code = GeneratePropertyCode(request.Type);
   var property = new Property(code, request.Title, request.Purpose, request.Type, request.City, request.District, request.Region, request.Condo, request.Price, request.Area, request.Bedrooms, request.Bathrooms, request.Parking, request.Description, request.Photos, false)
   { Status = "Publicado", Suites = request.Suites, LandArea = request.LandArea, CondoFee = request.CondoFee, PropertyTax = request.PropertyTax, OwnerName = request.OwnerName, OwnerPhone = request.OwnerPhone, OwnerEmail = request.OwnerEmail, ExactAddress = request.ExactAddress };
   if (!repo.GetAll().Any(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase))) { repo.Save(property, null); history.Add(new PropertyHistory { Code=property.Code, Action="Criado", Title=property.Title, Status=property.Status, User=User.Identity?.Name??"admin" }); }
  }
  TempData["Success"] = status == "Aceita" ? "Solicitação aceita e imóvel publicado." : "Solicitação recusada.";
  return RedirectToAction(nameof(OwnerRequests));
 }
 [HttpGet("leads"), Authorize(Roles="Admin")] public IActionResult Leads()=>View(leads.GetAll());
 [HttpGet("cadastros.json"), Authorize(Roles="Admin")] public IActionResult RegistrationOptions(){ var all=repo.GetAll().ToList(); return Json(new { streets=all.Select(x=>x.Extra.GetValueOrDefault("street")).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x), owners=all.Where(x=>!string.IsNullOrWhiteSpace(x.OwnerName)).GroupBy(x=>x.OwnerName,StringComparer.OrdinalIgnoreCase).Select(x=>{var p=x.OrderByDescending(v=>v.SourceUpdatedAt).First();return new { name=p.OwnerName, phone=p.OwnerPhone, email=p.OwnerEmail };}).OrderBy(x=>x.name) }); }
 [HttpGet("historico"), Authorize(Roles="Admin")] public IActionResult HistoryAll()=>View("HistoryVisual", history.GetAll());
 [HttpGet("historico/{code}"), Authorize(Roles="Admin")] public IActionResult History(string code)=>View("HistoryVisual", history.Get(code));
 [HttpPost("leads/{id}/status"), Authorize(Roles="Admin"), ValidateAntiForgeryToken] public IActionResult LeadStatus(string id,string status,string? notes){leads.UpdateStatus(id,status,notes??"");return RedirectToAction(nameof(Leads));}
 [HttpGet("editar/{code}"), Authorize(Roles="Admin")] public IActionResult Edit(string code){var p=repo.GetAll().FirstOrDefault(x=>x.Code.Equals(code,StringComparison.OrdinalIgnoreCase)); if(p is null)return NotFound(); ViewBag.OriginalCode=p.Code; ViewBag.Photos=p.Photos; var form=PropertyForm.From(p); form.OwnerName=p.OwnerName; form.OwnerPhone=p.OwnerPhone; form.OwnerEmail=p.OwnerEmail; form.ExactAddress=p.ExactAddress; PrepareForm(form); return View("Form",form);}
 [HttpPost("salvar"), Authorize(Roles="Admin"), ValidateAntiForgeryToken, RequestSizeLimit(52_428_800)]
 public async Task<IActionResult> Save(PropertyForm form,string? originalCode) {
  // Campos numéricos opcionais podem chegar como string vazia quando o usuário
  // apaga o valor no navegador. O binder não consegue converter "" para tipos
  // numéricos não anuláveis e cria a mensagem "The value '' is invalid.".
  foreach (var key in new[] { "Price", "Area", "TotalArea", "LandArea", "Bedrooms", "Suites", "Bathrooms", "Parking", "CondoFee", "PropertyTax", "RentPrice", "Floor", "UnitCount", "CoverPhotoIndex" })
  {
   if (ModelState.TryGetValue(key, out var state) && string.IsNullOrWhiteSpace(state.AttemptedValue)) ModelState.Remove(key);
  }
  if (!ModelState.IsValid)
  {
   foreach (var item in ModelState.Where(x => x.Value.Errors.Count > 0)) logger.LogWarning("Falha de validação no cadastro: campo {Field}, valor {Value}, erro {Error}", item.Key, item.Value.AttemptedValue, item.Value.Errors.FirstOrDefault()?.ErrorMessage);
  }
  // Em uma edição, recupera os dados anteriores para preservar fotos e campos importados.
  var previous=originalCode is null?null:repo.GetAll().FirstOrDefault(x=>x.Code.Equals(originalCode,StringComparison.OrdinalIgnoreCase));
  if(originalCode is not null && previous is null) return NotFound();
  if(form.Images.Count>10 || form.Images.Any(f=>f.Length>5_242_880 || f.Length==0)) ModelState.AddModelError("Images","Envie até 10 imagens de até 5 MB cada.");
  if(form.Suites>form.Bedrooms) ModelState.AddModelError("Suites","O número de suítes não pode superar o de quartos.");
  if(form.Purpose=="Venda e Locação") form.AlsoForRent=true;
  form.Code=previous?.Code ?? (string.IsNullOrWhiteSpace(form.Code) ? GeneratePropertyCode(form.Type) : form.Code.Trim());
  ModelState.Remove(nameof(form.Code));
  if(form.PublishToPortals) form.Status="Publicado";
  // Confere tamanho e assinatura dos arquivos antes de gravar JPEG ou PNG em uploads.
  var buffers=new List<(byte[] Data,string Ext)>();
  foreach(var file in form.Images.Take(10)) { if(file.Length>5_242_880 || file.Length==0) continue; using var ms=new MemoryStream(); await file.CopyToAsync(ms); var b=ms.ToArray(); var ext=ImageInspection.AllowedExtension(b); if(ext is null) ModelState.AddModelError("Images","Use imagens JPEG ou PNG válidas, com até 24 megapixels."); else buffers.Add((b,ext)); }
  if(!ModelState.IsValid) { ViewBag.OriginalCode=originalCode; ViewBag.Photos=previous?.Photos; PrepareForm(form); return View("Form",form); }
  var photos=previous?.Photos.ToList()??new List<string>();
   var created=new List<string>();
  var savedSuccessfully=false;
  // Nomes aleatórios evitam colisões; as novas fotos são adicionadas às já existentes.
   try { foreach(var (data,ext) in buffers) { var name=Guid.NewGuid().ToString("N")+ext; await using var input=new MemoryStream(data, writable:false); var stored=await objectStorage.PutAsync(name,input,ext==".png"?"image/png":"image/jpeg",data.Length,HttpContext.RequestAborted); created.Add(stored.StorageKey); photos.Add(objectStorage.ResolveUrl(stored.StorageKey)); }
  if(photos.Count>0) { var coverIndex=Math.Clamp(form.CoverPhotoIndex,0,photos.Count-1); if(coverIndex>0) { var cover=photos[coverIndex]; photos.RemoveAt(coverIndex); photos.Insert(0,cover); } }
  var primaryPurpose=form.Purpose=="Venda e Locação"?"Venda":form.Purpose;
  var extra=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"postalCode",form.PostalCode??""},{"state",form.State??""},{"street",form.Street??""},{"number",form.Number??""},{"complement",form.Complement??""},{"mapUrl",form.MapUrl??""},{"floor",form.Floor?.ToString()??""},{"unitCount",form.UnitCount?.ToString()??""},{"acceptsFinancing",form.AcceptsFinancing.ToString().ToLowerInvariant()},{"acceptsPet",form.AcceptsPet.ToString().ToLowerInvariant()},{"exchange",form.Exchange.ToString().ToLowerInvariant()},{"publishToPortals",form.PublishToPortals.ToString().ToLowerInvariant()},{"onSiteSign",form.OnSiteSign.ToString().ToLowerInvariant()},{"broker",form.Broker??""},{"capturer",form.Capturer??""},{"keyLocation",form.KeyLocation??""}};
  var p=new Property(form.Code.Trim(),form.Title.Trim(),primaryPurpose,form.Type.Trim(),form.City.Trim(),form.District.Trim(),form.Region??"",form.Condo??"",form.Price,form.Area,form.Bedrooms,form.Bathrooms,form.Parking,form.Description.Trim(),photos.ToArray(),form.Featured,previous?.SourceUrl??""){Status=form.Status,Suites=form.Suites,LandArea=form.LandArea,CondoFee=form.CondoFee,PropertyTax=form.PropertyTax,AdditionalPurpose=form.AlsoForRent?"Locação":"",RentPrice=form.AlsoForRent?form.RentPrice:null,Amenities=form.Amenities?.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().ToArray()??[],Extra=extra,SourceUpdatedAt=previous?.SourceUpdatedAt??"",PropertyTaxPeriod=previous?.PropertyTaxPeriod??"MONTHLY",CondoDescription=previous?.CondoDescription??"",VideoUrl=previous?.CondoDescription??""};
   p = p with { OwnerName=form.OwnerName?.Trim()??"", OwnerPhone=form.OwnerPhone?.Trim()??"", OwnerEmail=form.OwnerEmail?.Trim()??"", ExactAddress=form.ExactAddress?.Trim()??"", ViewCount=previous?.ViewCount??0, UniqueViewerCount=previous?.UniqueViewerCount??0, LastMonthlyReportAt=previous?.LastMonthlyReportAt };
   repo.Save(p,previous?.Code); savedSuccessfully=true;
   try { history.Add(new PropertyHistory { Code=p.Code, Action=previous is null?"Criado":"Atualizado", Title=p.Title, Status=p.Status, User=User.Identity?.Name??"admin" }); }
   catch (Exception ex) { logger.LogError(ex, "O imóvel {PropertyCode} foi salvo, mas o histórico não pôde ser registrado.", p.Code); }
  } catch(InvalidOperationException ex) { ModelState.AddModelError("",ex.Message); ViewBag.OriginalCode=originalCode; ViewBag.Photos=previous?.Photos; PrepareForm(form); return View("Form",form); }
  catch(IOException) { ModelState.AddModelError("Images","Não foi possível gravar as imagens no armazenamento configurado. Verifique as permissões da pasta de dados."); ViewBag.OriginalCode=originalCode; ViewBag.Photos=previous?.Photos; PrepareForm(form); return View("Form",form); }
  catch(UnauthorizedAccessException) { ModelState.AddModelError("Images","O armazenamento de imagens não está acessível para gravação. Verifique as permissões da pasta de dados."); ViewBag.OriginalCode=originalCode; ViewBag.Photos=previous?.Photos; PrepareForm(form); return View("Form",form); }
  finally { if(!savedSuccessfully) foreach(var path in created) { try { await objectStorage.DeleteAsync(path,HttpContext.RequestAborted); } catch(IOException) { logger.LogError("Não foi possível remover uma foto temporária após falha no cadastro."); } catch(UnauthorizedAccessException) { logger.LogError("Não foi possível remover uma foto temporária após falha no cadastro."); } } }
  logger.LogInformation("Imóvel {PropertyCode} salvo pelo administrador {Administrator}.",form.Code,User.Identity?.Name);
  TempData["Success"]=form.Status=="Publicado"?"Imóvel salvo e disponível no site.":"Rascunho salvo."; return RedirectToAction(nameof(Index));
 }
}
