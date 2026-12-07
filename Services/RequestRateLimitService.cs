using System.Collections.Concurrent;

namespace PaulaSouza.Services;

public sealed class RequestRateLimitService
{
    private sealed record Window(DateTimeOffset StartedAt, int Count);
    private readonly ConcurrentDictionary<string, Window> windows = new(StringComparer.Ordinal);

    public (bool Allowed, int Remaining, TimeSpan RetryAfter) TryAcquire(string key, int limit, TimeSpan period)
    {
        var now = DateTimeOffset.UtcNow;
        while (true)
        {
            if (!windows.TryGetValue(key, out var current) || now - current.StartedAt >= period)
            {
                var fresh = new Window(now, 1);
                if (windows.TryAdd(key, fresh)) return (true, limit - 1, period);
                continue;
            }

            var retry = period - (now - current.StartedAt);
            if (current.Count >= limit) return (false, 0, retry);
            var updated = current with { Count = current.Count + 1 };
            if (windows.TryUpdate(key, updated, current)) return (true, Math.Max(0, limit - updated.Count), retry);
        }
    }
}

public sealed class RequestRateLimitMiddleware(RequestDelegate next, RequestRateLimitService limiter)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Method.Equals("POST", StringComparison.OrdinalIgnoreCase) && GetRule(context.Request.Path) is { } rule)
        {
            var key = $"{rule.Name}:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
            var result = limiter.TryAcquire(key, rule.Limit, rule.Period);
            context.Response.Headers["RateLimit-Limit"] = rule.Limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
            context.Response.Headers["RateLimit-Remaining"] = result.Remaining.ToString(System.Globalization.CultureInfo.InvariantCulture);
            context.Response.Headers["RateLimit-Reset"] = Math.Max(1, (int)Math.Ceiling(result.RetryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!result.Allowed)
            {
                var seconds = Math.Max(1, (int)Math.Ceiling(result.RetryAfter.TotalSeconds));
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers["Retry-After"] = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                context.Response.ContentType = "text/plain; charset=utf-8";
                await context.Response.WriteAsync($"Limite atingido. Tentativas restantes: 0. Aguarde {seconds} segundos e tente novamente.");
                return;
            }
        }

        await next(context);
    }

    private static Rule? GetRule(PathString path) =>
        path.StartsWithSegments("/admin/login") || path.StartsWithSegments("/conta/login") || path.StartsWithSegments("/proprietario/login")
            ? new Rule("login", 5, TimeSpan.FromMinutes(1))
            : path.StartsWithSegments("/conta/cadastro") || path.StartsWithSegments("/imovel") || path.StartsWithSegments("/proprietario/formulario")
                ? new Rule("public-form", 10, TimeSpan.FromMinutes(10))
                : null;

    private sealed record Rule(string Name, int Limit, TimeSpan Period);
}
