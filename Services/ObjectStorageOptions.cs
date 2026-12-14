namespace PaulaSouza.Services;

public sealed class ObjectStorageOptions
{
    public const string SectionName = "ObjectStorage";
    public string Provider { get; set; } = "Local";
    public string? Root { get; set; }
    public string PublicBaseUrl { get; set; } = "/uploads";
    public string? Endpoint { get; set; }
    public string? Bucket { get; set; }
    public string? Region { get; set; }
    public string? AccessKey { get; set; }
    public string? SecretKey { get; set; }
    public bool ForcePathStyle { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 30;
    public int MaxConcurrentOperations { get; set; } = 4;
}
