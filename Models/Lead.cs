namespace PaulaSouza.Models;

// Registro centralizado para acompanhamento comercial no CRM administrativo.
public sealed class Lead
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Source { get; set; } = "";
    public string PropertyCode { get; set; } = "";
    public string PropertyTitle { get; set; } = "";
    public string Message { get; set; } = "";
    public string Status { get; set; } = "Novo";
    public string Notes { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Revision { get; set; }
}
