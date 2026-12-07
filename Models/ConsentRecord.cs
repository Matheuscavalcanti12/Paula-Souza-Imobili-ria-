namespace PaulaSouza.Models;

public sealed class ConsentRecord
{
    public string Username { get; set; } = "";
    public string Role { get; set; } = "";
    public string TermsVersion { get; set; } = "1.0";
    public string PrivacyVersion { get; set; } = "1.0";
    public DateTimeOffset AcceptedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
