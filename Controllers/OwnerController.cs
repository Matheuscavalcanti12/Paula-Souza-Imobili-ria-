using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PaulaSouza.Services;
using System.Security.Claims;
using System.Globalization;
using System.Text;

// Autenticação separada para proprietários, sem conceder acesso ao painel administrativo.
[Route("proprietario")]
public class OwnerController(IDatabaseUserAccountService accounts, ILogger<OwnerController> logger, ConsentStorage consents) : Controller
{
    private static readonly PasswordHasher<string> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword("owner", Guid.NewGuid().ToString("N"));
    // Aceita o e-mail informado com ou sem acento, evitando falhas de digitação/codificação no domínio.
    private static string NormalizeUsername(string value) => new string(value.Trim().Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).Normalize(NormalizationForm.FormC);
    [HttpGet("login"), AllowAnonymous] public IActionResult Login() => View();
    [HttpPost("login"), AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string username, string password, bool termsAccepted = false, bool privacyAccepted = false)
    {
        if (!termsAccepted || !privacyAccepted)
        {
            ModelState.AddModelError("consent", "É obrigatório ler e aceitar os Termos de Uso e a Política de Privacidade para entrar.");
            return View();
        }
        if ((username?.Length ?? 0) > 180 || (password?.Length ?? 0) > 1024) { ModelState.AddModelError("", "E-mail ou senha inválidos."); return View(); }
        var normalizedUsername = NormalizeUsername(username ?? "");
        var valid = await accounts.VerifyAsync(normalizedUsername, password ?? "", "Owner", HttpContext.RequestAborted);
        if (!valid) { logger.LogWarning("Tentativa de autenticação da área do proprietário recusada."); ModelState.AddModelError("", "E-mail ou senha inválidos."); return View(); }
        await consents.RecordIfNeededAsync(username!, "Owner", HttpContext.RequestAborted);
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, username!), new Claim(ClaimTypes.Role, "Owner") }, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        return RedirectToAction("OwnerForm", "Home");
    }
    [HttpPost("sair"), Authorize(Roles = "Owner"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme); return RedirectToAction(nameof(Login)); }
}
