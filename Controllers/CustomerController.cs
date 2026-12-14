using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PaulaSouza.Services;
using System.Security.Claims;

// Conta do cliente para favoritos sincronizados e preferências persistentes.
[Route("conta")]
public class CustomerController(IDatabaseUserAccountService accounts, IPropertyRepository properties, DataDeletionRequestStorage deletionRequests, ConsentStorage consents) : Controller
{
    private static readonly PasswordHasher<string> Hasher = new();
    [HttpGet("login"), AllowAnonymous] public IActionResult Login(string? returnUrl = null) { ViewBag.ReturnUrl = returnUrl; return View(); }
    [HttpPost("login"), AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string? username, string? password, string? returnUrl = null, bool termsAccepted = false, bool privacyAccepted = false)
    {
        ViewBag.ReturnUrl = returnUrl;
        if (!termsAccepted || !privacyAccepted)
        {
            ModelState.AddModelError("consent", "É obrigatório ler e aceitar os Termos de Uso e a Política de Privacidade para entrar.");
            return View();
        }
        if ((username?.Length ?? 0) > 180 || (password?.Length ?? 0) > 1024) { ModelState.AddModelError("", "E-mail ou senha inválidos."); ViewBag.ReturnUrl = returnUrl; return View(); }
        username = (username ?? "").Trim().ToLowerInvariant();
        if (!await accounts.VerifyAsync(username, password ?? "", "Customer", HttpContext.RequestAborted)) { ModelState.AddModelError("", "E-mail ou senha inválidos."); ViewBag.ReturnUrl = returnUrl; return View(); }
        await consents.RecordIfNeededAsync(username, "Customer", HttpContext.RequestAborted);
        await SignIn(username); return LocalRedirect(returnUrl is { Length: > 0 } && Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }
    [HttpGet("cadastro"), AllowAnonymous] public IActionResult Register() => View();
    [HttpPost("cadastro"), AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("public-form")]
    public async Task<IActionResult> Register(string? username, string? password, string? confirmation)
    {
        if ((username?.Length ?? 0) > 180 || (password?.Length ?? 0) > 1024 || (confirmation?.Length ?? 0) > 1024) { ModelState.AddModelError("", "Os dados informados são inválidos."); return View(); }
        username = (username ?? "").Trim().ToLowerInvariant(); password ??= ""; confirmation ??= "";
        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(username)) ModelState.AddModelError("username", "Informe um e-mail válido.");
        if (password.Length < 8) ModelState.AddModelError("password", "A senha deve ter pelo menos 8 caracteres.");
        if (password != confirmation) ModelState.AddModelError("confirmation", "As senhas não conferem.");
        if (!ModelState.IsValid || !await accounts.AddCustomerAsync(new PaulaSouza.Models.CustomerAccount { Username = username, PasswordHash = Hasher.HashPassword(username, password) }, HttpContext.RequestAborted)) { if (ModelState.IsValid) ModelState.AddModelError("username", "Este e-mail já possui uma conta."); return View(); }
        await SignIn(username); return RedirectToAction("Index", "Home");
    }
    [HttpPost("sair"), Authorize(Roles = "Customer"), ValidateAntiForgeryToken] public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(); return RedirectToAction("Index", "Home"); }
    [HttpGet("favoritos"), Authorize(Roles = "Customer,Owner")] public async Task<IActionResult> FavoritesPage()
    {
        var favoriteCodes = await accounts.GetFavoritesAsync(User.Identity!.Name!, HttpContext.RequestAborted);
        var items = properties.GetAll().Where(x => x.Status == "Publicado" && favoriteCodes.Contains(x.Code, StringComparer.OrdinalIgnoreCase)).ToList();
        return View("Favorites", items);
    }
    [HttpGet("favoritos.json"), Authorize(Roles = "Customer,Owner")] public async Task<IActionResult> Favorites() => Json(await accounts.GetFavoritesAsync(User.Identity!.Name!, HttpContext.RequestAborted));
    [HttpPost("favoritos/{code}"), Authorize(Roles = "Customer,Owner"), ValidateAntiForgeryToken] public async Task<IActionResult> AddFavorite(string code) { if (!properties.GetAll().Any(x => x.Status == "Publicado" && x.Code.Equals(code, StringComparison.OrdinalIgnoreCase))) return NotFound(); await accounts.SetFavoriteAsync(User.Identity!.Name!, code, true, HttpContext.RequestAborted); return Ok(); }
    [HttpDelete("favoritos/{code}"), Authorize(Roles = "Customer,Owner"), ValidateAntiForgeryToken] public async Task<IActionResult> RemoveFavorite(string code) { await accounts.SetFavoriteAsync(User.Identity!.Name!, code, false, HttpContext.RequestAborted); return Ok(); }
    [HttpPost("exclusao"), Authorize(Roles = "Customer,Owner"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestDeletion()
    {
        deletionRequests.Add(new PaulaSouza.Models.DataDeletionRequest { Username = User.Identity?.Name ?? "", Role = User.IsInRole("Owner") ? "Owner" : "Customer" });
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["DeletionRequested"] = "Recebemos sua solicitação de exclusão. Nossa equipe fará a confirmação conforme a política de privacidade.";
        return RedirectToAction(nameof(Login));
    }
    private async Task SignIn(string username) { var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, username), new Claim(ClaimTypes.Role, "Customer") }, CookieAuthenticationDefaults.AuthenticationScheme); await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity)); }
}
