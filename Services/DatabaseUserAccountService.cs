using Microsoft.AspNetCore.Identity;
using Npgsql;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

/// <summary>Autenticação, cadastro e favoritos persistidos exclusivamente no PostgreSQL.</summary>
public interface IDatabaseUserAccountService
{
    Task<bool> VerifyAsync(string username, string password, string role, CancellationToken ct);
    Task<bool> AddCustomerAsync(CustomerAccount account, CancellationToken ct);
    Task<IReadOnlySet<string>> GetFavoritesAsync(string username, CancellationToken ct);
    Task SetFavoriteAsync(string username, string code, bool favorite, CancellationToken ct);
}

public sealed class DatabaseUserAccountService(IConfiguration configuration) : IDatabaseUserAccountService
{
    private readonly string connectionString = configuration.GetConnectionString("Default") ?? throw new InvalidOperationException("ConnectionStrings:Default não foi configurada.");
    private static readonly PasswordHasher<string> Hasher = new();

    public async Task<bool> VerifyAsync(string username, string password, string role, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT u.password_hash FROM users u INNER JOIN user_roles ur ON ur.user_id=u.id INNER JOIN roles r ON r.id=ur.role_id WHERE u.normalized_user_name=UPPER(@username) AND r.normalized_name=UPPER(@role) AND u.is_active=TRUE LIMIT 1", connection);
        command.Parameters.AddWithValue("username", username); command.Parameters.AddWithValue("role", role);
        var hash = (string?)await command.ExecuteScalarAsync(ct); if (string.IsNullOrWhiteSpace(hash)) return false;
        return Hasher.VerifyHashedPassword(username, hash, password) != PasswordVerificationResult.Failed;
    }

    public async Task<bool> AddCustomerAsync(CustomerAccount account, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct); await using var transaction = await connection.BeginTransactionAsync(ct);
        var id = Guid.NewGuid(); var hash = account.PasswordHash; await using var user = new NpgsqlCommand("INSERT INTO users(id,user_name,normalized_user_name,email,normalized_email,email_confirmed,password_hash,security_stamp,concurrency_stamp,is_active,created_at_utc) VALUES (@id,@name,UPPER(@name),@name,UPPER(@name),TRUE,@hash,@stamp,@stamp,TRUE,@created) ON CONFLICT(normalized_user_name) DO NOTHING", connection, transaction);
        user.Parameters.AddWithValue("id", id); user.Parameters.AddWithValue("name", account.Username); user.Parameters.AddWithValue("hash", hash); user.Parameters.AddWithValue("stamp", id.ToString()); user.Parameters.AddWithValue("created", account.CreatedAt); if (await user.ExecuteNonQueryAsync(ct) == 0) return false;
        await using var role = new NpgsqlCommand("INSERT INTO user_roles(user_id,role_id) SELECT @id,r.id FROM roles r WHERE r.normalized_name='CUSTOMER' ON CONFLICT DO NOTHING", connection, transaction); role.Parameters.AddWithValue("id", id); await role.ExecuteNonQueryAsync(ct); await transaction.CommitAsync(ct); return true;
    }

    public async Task<IReadOnlySet<string>> GetFavoritesAsync(string username, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct); await using var command = new NpgsqlCommand("SELECT p.code FROM favorites f INNER JOIN users u ON u.id=f.user_id INNER JOIN properties p ON p.id=f.property_id WHERE u.normalized_user_name=UPPER(@username)", connection); command.Parameters.AddWithValue("username", username); await using var reader = await command.ExecuteReaderAsync(ct); var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase); while (await reader.ReadAsync(ct)) result.Add(reader.GetString(0)); return result;
    }

    public async Task SetFavoriteAsync(string username, string code, bool favorite, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(favorite ? "INSERT INTO favorites(user_id,property_id,created_at_utc) SELECT u.id,p.id,CURRENT_TIMESTAMP FROM users u CROSS JOIN properties p WHERE u.normalized_user_name=UPPER(@username) AND p.code=@code ON CONFLICT DO NOTHING" : "DELETE FROM favorites f USING users u, properties p WHERE f.user_id=u.id AND f.property_id=p.id AND u.normalized_user_name=UPPER(@username) AND p.code=@code", connection); command.Parameters.AddWithValue("username", username); command.Parameters.AddWithValue("code", code); await command.ExecuteNonQueryAsync(ct);
    }
}
