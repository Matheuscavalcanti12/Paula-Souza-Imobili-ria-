using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace PaulaSouza.Middleware;

/// <summary>Converte falhas não tratadas da API em ProblemDetails sem expor detalhes internos.</summary>
public sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("Requisição da API cancelada pelo cliente em {Path}.", context.Request.Path);
        }
        catch (Exception ex) when (!context.Response.HasStarted &&
            (ex is NpgsqlException { IsTransient: true } or Amazon.S3.AmazonS3Exception or HttpRequestException
                or StackExchange.Redis.RedisException or TimeoutException or TaskCanceledException))
        {
            logger.LogWarning("Dependência indisponível {Type}, trace {Trace}", ex.GetType().Name, context.TraceIdentifier);
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        }
        catch (Exception exception) when (context.Request.Path.StartsWithSegments("/api") && !context.Response.HasStarted)
        {
            var status = exception is PostgresException { SqlState: "23505" }
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status500InternalServerError;

            logger.LogError(exception, "Falha não tratada na API {Method} {Path}.", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = status == StatusCodes.Status409Conflict ? "Conflito de dados" : "Erro interno",
                Detail = status == StatusCodes.Status409Conflict
                    ? "A operação entra em conflito com um registro existente."
                    : "Não foi possível concluir a operação.",
                Instance = context.Request.Path
            }, context.RequestAborted);
        }
    }
}
