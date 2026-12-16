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
using StackExchange.Redis;
using Yarp.ReverseProxy.Forwarder;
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
var role = builder.Configuration["ProcessRole"] ?? "Combined";
builder.Services.AddSingleton<OperationalTelemetry>();
if (role == "Proxy")
{
    builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetRequiredSection("ReverseProxy"))
        .ConfigureHttpClient((_, client) => client.ConnectTimeout = TimeSpan.FromSeconds(3));
    var proxy = builder.Build();
    proxy.MapReverseProxy(pipeline =>
    {
        pipeline.Use(async (ctx, next) =>
        {
            // O diagnóstico é somente local da réplica; nunca o encaminhar pelo gateway.
            if (ctx.Request.Path.StartsWithSegments("/ops/telemetry"))
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            var feature = ctx.GetReverseProxyFeature();
            var candidates = feature.AvailableDestinations;
            await next();
            // A réplica pode cair entre duas sondagens. Nunca repetir um envio de formulário.
            if (ctx.Request.Method is not ("GET" or "HEAD") || ctx.Response.HasStarted ||
                ctx.RequestAborted.IsCancellationRequested || candidates.Count < 2 ||
                ctx.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestBodyDetectionFeature>()?.CanHaveBody != false ||
                ctx.GetForwarderErrorFeature()?.Error != ForwarderError.Request ||
                feature.ProxiedDestination is not { } failed) return;
            feature.AvailableDestinations = candidates.Where(d => d != failed).ToArray();
            ctx.Features.Set<IForwarderErrorFeature>(null);
            ctx.Response.Clear();
            ctx.Response.Headers["X-Proxy-Retry"] = "1";
            await next();
        });
        pipeline.UseLoadBalancing();
        pipeline.UsePassiveHealthChecks();
    });
    if (builder.Configuration.GetValue<bool>("Telemetry:DiagnosticsEndpointEnabled") && builder.Environment.IsDevelopment())
        proxy.MapGet("/ops/telemetry", (OperationalTelemetry telemetry) => Results.Json(telemetry.Snapshot(builder.Configuration["InstanceId"] ?? "proxy")));
    proxy.Run();
    return;
}
if (role is not ("Web" or "Worker" or "Combined")) throw new InvalidOperationException("ProcessRole inválido.");
if (builder.Configuration.GetValue<bool>("Storage:Shared") && role == "Combined")
    throw new InvalidOperationException("Escolha Web ou Worker para armazenamento compartilhado.");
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
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddCheck<PostgresHealthCheck>("postgres", tags: ["readiness"]);
builder.Services.AddSingleton<NpgsqlDataSource>(_ => DynamicPostgresDataSourceFactory.Create(builder.Configuration));
builder.Services.AddScoped<IPropertyDatabaseService, PropertyDatabaseService>();
builder.Services.AddScoped<IDatabaseUserAccountService, DatabaseUserAccountService>();
if (builder.Configuration.GetConnectionString("Redis") is { Length: > 0 } redisConnection)
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));
builder.Services.AddSingleton<RequestRateLimitService>();
if (builder.Configuration.GetValue<bool>("Storage:Shared") && role == "Web")
{
    builder.Services.AddHealthChecks().AddCheck<SharedStorageHealthCheck>("shared", tags: ["readiness"], timeout: TimeSpan.FromSeconds(2));
}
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
            MaxErrorRetry = 1,
            Timeout = TimeSpan.FromSeconds(Math.Clamp(objectStorageOptions.TimeoutSeconds, 1, 300))
        };
        s3Config.AuthenticationRegion = objectStorageOptions.Region ?? "us-east-1";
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
if (role != "Web")
{
    builder.Services.AddHostedService<MonthlyOwnerReportWorker>();
    builder.Services.AddHostedService<DatabaseBackupService>();
}
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o=> { o.LoginPath="/admin/login"; o.Cookie.HttpOnly=true; o.Cookie.SameSite=SameSiteMode.Strict; o.Cookie.SecurePolicy=builder.Environment.IsDevelopment()?CookieSecurePolicy.SameAsRequest:CookieSecurePolicy.Always; o.ExpireTimeSpan=TimeSpan.FromHours(8); o.SlidingExpiration=false; o.Events.OnRedirectToLogin=ctx=>{if(ctx.Request.Path.StartsWithSegments("/api")){ctx.Response.StatusCode=StatusCodes.Status401Unauthorized;return Task.CompletedTask;}ctx.Response.Redirect(ctx.Request.Path.StartsWithSegments("/proprietario")||ctx.Request.Path.StartsWithSegments("/anunciar-imovel")?"/proprietario/login":ctx.Request.Path.StartsWithSegments("/conta")?"/conta/login":"/admin/login");return Task.CompletedTask;}; o.Events.OnRedirectToAccessDenied=ctx=>{if(ctx.Request.Path.StartsWithSegments("/api")){ctx.Response.StatusCode=StatusCodes.Status403Forbidden;return Task.CompletedTask;}ctx.Response.Redirect("/admin/login");return Task.CompletedTask;}; });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    if (builder.Configuration.GetValue<int>("Concurrency:PermitLimit") is > 0 and var limit)
    {
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
            ctx.Request.Path.StartsWithSegments("/health")
                ? RateLimitPartition.GetNoLimiter("health")
                : RateLimitPartition.GetConcurrencyLimiter("web", _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = limit,
                    QueueLimit = builder.Configuration.GetValue<int>("Concurrency:QueueLimit"),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                }));
        options.OnRejected = (rejection, _) =>
        {
            rejection.HttpContext.Response.Headers.RetryAfter = "1";
            return ValueTask.CompletedTask;
        };
    }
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
// Mantém as chaves estáveis entre reinícios do processo para não invalidar o login do usuário.
builder.Services.AddDataProtection().SetApplicationName(builder.Configuration["DataProtection:ApplicationName"] ?? "PaulaSouza")
    .PersistKeysToFileSystem(new DirectoryInfo(storage.KeysPath!));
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
if (builder.Configuration.GetValue<bool>("Telemetry:DiagnosticsEndpointEnabled") && !app.Environment.IsDevelopment())
    throw new InvalidOperationException("Telemetry:DiagnosticsEndpointEnabled só pode ser usado em Development.");
if (role == "Worker")
{
    app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = _ => false
    });
    app.MapHealthChecks("/health/ready");
    if (builder.Configuration.GetValue<bool>("Telemetry:DiagnosticsEndpointEnabled"))
        app.MapGet("/ops/telemetry", (OperationalTelemetry telemetry) => Results.Json(telemetry.Snapshot(builder.Configuration["InstanceId"] ?? "worker")));
    app.Run();
    return;
}
if (app.Environment.IsDevelopment() && builder.Configuration["InstanceId"] is { } instance)
    app.Use(async (ctx, next) => { ctx.Response.Headers["X-Instance"] = instance; await next(); });
// Cultura brasileira para valores e datas; a ordem dos middlewares controla acesso e rotas.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
if(trustedProxies.Length>0) app.UseForwardedHeaders();
if(!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/erro"); app.UseHsts(); app.UseHttpsRedirection(); }
app.UseMiddleware<ApiExceptionMiddleware>();
app.Use(async (context, next) => {
 if (app.Environment.IsDevelopment() && System.Diagnostics.Activity.Current is { } activity)
     context.Response.Headers["X-Trace-Id"] = activity.TraceId.ToString();
 context.Response.Headers.XContentTypeOptions="nosniff";
 context.Response.Headers.XFrameOptions="DENY";
 context.Response.Headers["Referrer-Policy"]="strict-origin-when-cross-origin";
 if(!app.Environment.IsDevelopment() && context.Request.IsHttps) context.Response.Headers["Strict-Transport-Security"]="max-age=31536000";
 context.Response.Headers.ContentSecurityPolicy="default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:; connect-src 'self' https://viacep.com.br; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
 if(context.Request.Path.StartsWithSegments("/admin")) context.Response.Headers.CacheControl="no-store";
 await next();
});
// O provedor S3 nunca consulta os arquivos estáticos locais.
var uploadProviders = new List<IFileProvider> { new PhysicalFileProvider(storage.UploadsPath) };
if (!string.IsNullOrWhiteSpace(storage.SecondaryUploadsPath) && Directory.Exists(storage.SecondaryUploadsPath)) uploadProviders.Add(new PhysicalFileProvider(storage.SecondaryUploadsPath));
if (!string.IsNullOrWhiteSpace(storage.LegacyUploadsPath) && Directory.Exists(storage.LegacyUploadsPath)) uploadProviders.Add(new PhysicalFileProvider(storage.LegacyUploadsPath));
app.UseRouting();
app.UseCors("ConfiguredOrigins");
app.UseRateLimiter();
app.UseAuthentication();
app.Map("/uploads", uploads =>
{
    if (!objectStorageOptions.Provider.Equals("S3", StringComparison.OrdinalIgnoreCase))
        uploads.UseStaticFiles(new StaticFileOptions { FileProvider = new CompositeFileProvider(uploadProviders) });
    else
        uploads.Run(async ctx =>
        {
            var name = ctx.Request.Path.Value?.TrimStart('/') ?? "";
            var mime = Path.GetExtension(name).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => null
            };
            if (mime == null || name.Length > 504 || ctx.Request.Method is not ("GET" or "HEAD") ||
                name.Contains('\\') || name.Contains(':') || name.Split('/').Any(x => x is "" or "." or ".."))
            { ctx.Response.StatusCode = 404; return; }
            ctx.Response.Headers.CacheControl = "private, no-store";
            var db = ctx.RequestServices.GetRequiredService<NpgsqlDataSource>();
            await using (var access = db.CreateCommand("""
                SELECT EXISTS (
                    SELECT 1 FROM property_photos pp JOIN properties p ON pp.property_id=p.id
                    WHERE pp.storage_key=@url AND (p.status='Publicado' OR @admin OR
                        (@owner<>'' AND lower(p.owner_email)=lower(@owner)))
                ) OR ((@admin OR @owner<>'') AND EXISTS (
                    SELECT 1 FROM owner_property_requests r
                    WHERE (@admin OR lower(r.owner_email)=lower(@owner))
                    AND (r.form_json::jsonb->'photos') @> jsonb_build_array(@url::text)
                ))
                """))
            {
                access.Parameters.AddWithValue("url", "/uploads/" + name);
                access.Parameters.AddWithValue("admin", ctx.User.IsInRole("Admin"));
                access.Parameters.AddWithValue("owner", ctx.User.IsInRole("Owner") ? ctx.User.Identity?.Name ?? "" : "");
                if (await access.ExecuteScalarAsync(ctx.RequestAborted) is not true)
                { ctx.Response.StatusCode = 404; return; }
            }
            var objects = ctx.RequestServices.GetRequiredService<IObjectStorage>();
            var generated = System.Text.RegularExpressions.Regex.IsMatch(name, @"^(owner-)?[a-fA-F0-9]{32}\.(jpg|jpeg|png)$");
            await using var stream = await objects.OpenReadAsync("uploads/" + name, ctx.RequestAborted)
                ?? (generated ? await objects.OpenReadAsync(name, ctx.RequestAborted) : null);
            if (stream == null) { ctx.Response.StatusCode = 404; return; }
            ctx.Response.ContentType = mime;
            if (ctx.Request.Method == "GET") await stream.CopyToAsync(ctx.Response.Body, ctx.RequestAborted);
        });
});
app.UseStaticFiles(); app.UseMiddleware<RequestRateLimitMiddleware>(); app.UseAuthorization();
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("readiness")
});
if (builder.Configuration.GetValue<bool>("Telemetry:DiagnosticsEndpointEnabled"))
    app.MapGet("/ops/telemetry", (OperationalTelemetry telemetry) => Results.Json(telemetry.Snapshot(builder.Configuration["InstanceId"] ?? "web")));
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Run();
