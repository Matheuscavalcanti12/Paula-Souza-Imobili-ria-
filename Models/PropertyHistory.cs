namespace PaulaSouza.Models;
public sealed class PropertyHistory { public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Code { get; set; } = ""; public string Action { get; set; } = ""; public string Title { get; set; } = ""; public string Status { get; set; } = ""; public string User { get; set; } = ""; public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow; }
