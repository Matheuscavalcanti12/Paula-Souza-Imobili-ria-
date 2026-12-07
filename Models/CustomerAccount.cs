namespace PaulaSouza.Models;

// Conta de cliente usada para sincronizar favoritos entre dispositivos.
public sealed class CustomerAccount
{
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public List<string> FavoriteCodes { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
