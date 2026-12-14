using PaulaSouza.Services;
using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;
using System.Net;
using System.Threading.RateLimiting;
using System.Text;
using PaulaSouza.Middleware;
using Npgsql;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
// Comando auxiliar: gera o hash usado na configuração de uma conta administrativa.
if (args.Contains("--gerar-hash")) {
 Console.Write("Digite uma senha forte: ");
 string? password;
 if(Console.IsInputRedirected) password=Console.ReadLine();
 else { var input=new StringBuilder(); while(true) { var key=Console.ReadKey(intercept:true); if(key.Key==ConsoleKey.Enter) break; if(key.Key==ConsoleKey.Backspace) { if(input.Length>0) input.Length--; } else if(!char.IsControl(key.KeyChar)) input.Append(key.KeyChar); } Console.WriteLine(); password=input.ToString(); }
 if(string.IsNullOrWhiteSpace(password) || password.Length<9) { Console.Error.WriteLine("Use pelo menos 9 caracteres."); Environment.ExitCode=1; return; }
 Console.WriteLine(new PasswordHasher<string>().HashPassword("admin",password)); return;
}
var builder = WebApplication.CreateBuilder(args);
// O console pode ser coletado pelo serviço de hospedagem sem depender do Event Log do Windows.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
var storage = new CatalogStorage(builder.Environment, builder.Configuration);
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("A conexão PostgreSQL é obrigatória. Configure ConnectionStrings:Default antes de iniciar o sistema.");
if (!builder.Environment.IsDevelopment())
{
 var hosts = builder.Configuration["AllowedHosts"];
 if (string.IsNullOrWhiteSpace(hosts) || hosts.Contains('*') || hosts.Split(';',StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(host=>host is "0.0.0.0" or "[::]")) throw new InvalidOperationException("Em produção, configure AllowedHosts com o domínio autorizado.");
}
// Registra o MVC, o repositório de imóveis e a autenticação por cookie.
builder.Services.AddControllersWithViews();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddCheck<PostgresHealthCheck>("postgres", tags: ["readiness"]);
builder.Services.AddSingleton<NpgsqlDataSource>(_ => DynamicPostgresDataSourceFactory.Create(builder.Configuration));
builder.Services.AddScoped<IPropertyDatabaseService, PropertyDatabaseService>();
builder.Services.AddScoped<IDatabaseUserAccountService, DatabaseUserAccountService>();
builder.Services.AddSingleton<RequestRateLimitService>();
builder.Services.AddSingleton<DataDeletionRequestStorage>();
builder.Services.AddSingleton<ConsentStorage>();
builder.Services.AddCors(options => options.AddPolicy("ConfiguredOrigins", policy =>
{
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (origins.Length == 0) policy.SetIsOriginAllowed(_ => false);
    else policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
}));
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
 options.MultipartBodyLengthLimit = 52_428_800;
 options.ValueLengthLimit = 10_000;
 options.MultipartHeadersLengthLimit = 16_384;
});
builder.Services.AddSingleton(storage);
var objectStorageOptions = builder.Configuration.GetSection(ObjectStorageOptions.SectionName).Get<ObjectStorageOptions>() ?? new ObjectStorageOptions();
builder.Services.AddSingleton(objectStorageOptions);
if (objectStorageOptions.Provider.Equals("S3", StringComparison.OrdinalIgnoreCase))
{
    if (string.IsNullOrWhiteSpace(objectStorageOptions.Endpoint) || string.IsNullOrWhiteSpace(objectStorageOptions.Bucket) || string.IsNullOrWhiteSpace(objectStorageOptions.AccessKey) || string.IsNullOrWhiteSpace(objectStorageOptions.SecretKey))
        throw new InvalidOperationException("ObjectStorage S3 exige Endpoint, Bucket e credenciais fornecidas por configuração segura.");
    builder.Services.AddSingleton<IAmazonS3>(_ =>
    {
        var s3Config = new AmazonS3Config
        {
            ServiceURL = objectStorageOptions.Endpoint,
            ForcePathStyle = objectStorageOptions.ForcePathStyle,
            Timeout = TimeSpan.FromSeconds(Math.Clamp(objectStorageOptions.TimeoutSeconds, 1, 300))
        };
        if (!string.IsNullOrWhiteSpace(objectStorageOptions.Region)) s3Config.RegionEndpoint = RegionEndpoint.GetBySystemName(objectStorageOptions.Region);
        return new AmazonS3Client(new BasicAWSCredentials(objectStorageOptions.AccessKey, objectStorageOptions.SecretKey), s3Config);
    });
    builder.Services.AddSingleton<IObjectStorage, S3CompatibleObjectStorage>();
}
else
{
    builder.Services.AddSingleton<IObjectStorage>(_ => new LocalObjectStorage(objectStorageOptions.Root ?? storage.UploadsPath, objectStorageOptions));
}
// O catálogo é exclusivamente PostgreSQL; não existe fallback para properties.json.
builder.Services.AddSingleton<IPropertyRepository, DatabasePropertyRepository>();
builder.Services.AddSingleton<AppointmentStorage>();
builder.Services.AddSingleton<VisitCaptureStorage>();
builder.Services.AddSingleton<OwnerPropertyRequestStorage>();
builder.Services.AddSingleton<LeadStorage>();
builder.Services.AddSingleton<AlertStorage>();
builder.Services.AddSingleton<PropertyHistoryStorage>();
builder.Services.AddHostedService<MonthlyOwnerReportWorker>();
builder.Services.AddHostedService<DatabaseBackupService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o=> { o.LoginPath="/admin/login"; o.Cookie.HttpOnly=true; o.Cookie.SameSite=SameSiteMode.Strict; o.Cookie.SecurePolicy=builder.Environment.IsDevelopment()?CookieSecurePolicy.SameAsRequest:CookieSecurePolicy.Always; o.ExpireTimeSpan=TimeSpan.FromHours(8); o.SlidingExpiration=false; o.Events.OnRedirectToLogin=ctx=>{if(ctx.Request.Path.StartsWithSegments("/api")){ctx.Response.StatusCode=StatusCodes.Status401Unauthorized;return Task.CompletedTask;}ctx.Response.Redirect(ctx.Request.Path.StartsWithSegments("/proprietario")||ctx.Request.Path.StartsWithSegments("/anunciar-imovel")?"/proprietario/login":ctx.Request.Path.StartsWithSegments("/conta")?"/conta/login":"/admin/login");return Task.CompletedTask;}; o.Events.OnRedirectToAccessDenied=ctx=>{if(ctx.Request.Path.StartsWithSegments("/api")){ctx.Response.StatusCode=StatusCodes.Status403Forbidden;return Task.CompletedTask;}ctx.Response.Redirect("/admin/login");return Task.CompletedTask;}; });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("login", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(5);
        limiter.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("public-form", limiter =>
    {
        limiter.PermitLimit = 30;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});
// Mantém qualquer sessão autenticada persistente por 30 dias, evitando novo cadastro/login a cada navegação ou reinício.
builder.Services.PostConfigure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
{
 options.Cookie.Name = "PaulaSouza.Auth.v2";
 options.Events.OnSigningIn = context =>
 {
  context.Properties.IsPersistent = false;
  context.Properties.ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8);
  context.Properties.AllowRefresh = false;
  return Task.CompletedTask;
 };
});
// Limita tentativas de login neste processo; uma publicação exige proteção adicional.
// Mantém as chaves estáveis entre reinícios do processo para não invalidar o login do usuário.
builder.Services.AddDataProtection().SetApplicationName("PaulaSouza").PersistKeysToFileSystem(new DirectoryInfo(storage.KeysPath!));
var trustedProxies=builder.Configuration.GetSection("TrustedProxies").Get<string[]>() ?? [];
builder.Services.Configure<ForwardedHeadersOptions>(options => {
 options.ForwardedHeaders=ForwardedHeaders.XForwardedFor|ForwardedHeaders.XForwardedProto;
#if NET10_0_OR_GREATER
 options.KnownIPNetworks.Clear();
#else
 options.KnownNetworks.Clear();
#endif
 options.KnownProxies.Clear();
 foreach(var proxy in trustedProxies) { if(!IPAddress.TryParse(proxy,out var address)) throw new InvalidOperationException("TrustedProxies contém um endereço IP inválido."); options.KnownProxies.Add(address); }
});
builder.Services.AddHttpsRedirection(options => options.HttpsPort=443);
var app = builder.Build();
// Cultura brasileira para valores e datas; a ordem dos middlewares controla acesso e rotas.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
if(trustedProxies.Length>0) app.UseForwardedHeaders();
if(!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/erro"); app.UseHsts(); app.UseHttpsRedirection(); }
app.UseMiddleware<ApiExceptionMiddleware>();
app.Use(async (context, next) => {
 context.Response.Headers.XContentTypeOptions="nosniff";
 context.Response.Headers.XFrameOptions="DENY";
 context.Response.Headers["Referrer-Policy"]="strict-origin-when-cross-origin";
 if(!app.Environment.IsDevelopment() && context.Request.IsHttps) context.Response.Headers["Strict-Transport-Security"]="max-age=31536000";
 context.Response.Headers.ContentSecurityPolicy="default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:; connect-src 'self' https://viacep.com.br; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
 if(context.Request.Path.StartsWithSegments("/admin")) context.Response.Headers.CacheControl="no-store";
 await next();
});
// A pasta configurada é a única origem de /uploads; arquivos ausentes não voltam ao wwwroot.
var uploadProviders = new List<IFileProvider> { new PhysicalFileProvider(storage.UploadsPath) };
if (!string.IsNullOrWhiteSpace(storage.SecondaryUploadsPath) && Directory.Exists(storage.SecondaryUploadsPath)) uploadProviders.Add(new PhysicalFileProvider(storage.SecondaryUploadsPath));
if (!string.IsNullOrWhiteSpace(storage.LegacyUploadsPath) && Directory.Exists(storage.LegacyUploadsPath)) uploadProviders.Add(new PhysicalFileProvider(storage.LegacyUploadsPath));
app.Map("/uploads", uploads => uploads.UseStaticFiles(new StaticFileOptions { FileProvider = new CompositeFileProvider(uploadProviders) }));
app.UseStaticFiles(); app.UseRouting(); app.UseCors("ConfiguredOrigins"); app.UseMiddleware<RequestRateLimitMiddleware>(); app.UseRateLimiter(); app.UseAuthentication(); app.UseAuthorization();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("readiness")
});
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
