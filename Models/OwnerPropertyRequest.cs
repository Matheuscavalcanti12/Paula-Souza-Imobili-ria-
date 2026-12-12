namespace PaulaSouza.Models;

// Solicitação pública de anúncio; usa o mesmo conjunto de campos do cadastro administrativo.
public sealed class OwnerPropertyRequest : PropertyForm
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public new string Status { get; set; } = "Pendente";
    public DateTime? ReviewedAt { get; set; }
    public string ReviewNote { get; set; } = "";
    public bool ShowReviewNoteToOwner { get; set; }
}
