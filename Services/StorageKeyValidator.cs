namespace PaulaSouza.Services;

internal static class StorageKeyValidator
{
    public static string Normalize(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey)) throw new ArgumentException("Storage key não pode ser vazia.", nameof(storageKey));
        var normalized = storageKey.Trim().Replace('\\', '/').TrimStart('/');
        if (normalized.Length > 512 || normalized.Contains('\0') || normalized.Split('/').Any(segment => segment is "" or "." or "..")) throw new ArgumentException("Storage key inválida.", nameof(storageKey));
        if (Path.IsPathRooted(normalized) || normalized.Contains(':')) throw new ArgumentException("Storage key absoluta não é permitida.", nameof(storageKey));
        return normalized;
    }
}
