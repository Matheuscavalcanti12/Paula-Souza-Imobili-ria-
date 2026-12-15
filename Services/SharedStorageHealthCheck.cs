using Amazon.S3;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace PaulaSouza.Services;

public sealed class SharedStorageHealthCheck(IConnectionMultiplexer redis, IAmazonS3 s3,
    ObjectStorageOptions storage, IHttpContextAccessor http, IWebHostEnvironment environment) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        var redisTime = await redis.GetDatabase().PingAsync().WaitAsync(cancellationToken);
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        await s3.ListObjectsV2Async(new() { BucketName = storage.Bucket, MaxKeys = 1 }, cancellationToken);
        var s3Time = System.Diagnostics.Stopwatch.GetElapsedTime(start);
        if (environment.IsDevelopment() && http.HttpContext is { } ctx)
            ctx.Response.Headers["Server-Timing"] = FormattableString.Invariant(
                $"redis;dur={redisTime.TotalMilliseconds:F2}, s3;dur={s3Time.TotalMilliseconds:F2}");
        return HealthCheckResult.Healthy();
    }
}
