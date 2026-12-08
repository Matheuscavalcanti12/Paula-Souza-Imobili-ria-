using Npgsql;

namespace PaulaSouza.Services;

/// <summary>Registra o aceite dos termos diretamente vinculado ao usuário PostgreSQL.</summary>
public sealed class ConsentStorage(IConfiguration configuration)
{
    public const string TermsVersion = "1.0";
    public const string PrivacyVersion = "1.0";
    private readonly string connectionString = configuration.GetConnectionString("Default") ?? throw new InvalidOperationException("ConnectionStrings:Default não foi configurada.");

    public async Task RecordIfNeededAsync(string username, string role, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("INSERT INTO user_consents(user_id,terms_version,privacy_version,accepted_at_utc) SELECT u.id,@terms,@privacy,CURRENT_TIMESTAMP FROM users u INNER JOIN user_roles ur ON ur.user_id=u.id INNER JOIN roles r ON r.id=ur.role_id WHERE u.normalized_user_name=UPPER(@username) AND r.normalized_name=UPPER(@role) AND NOT EXISTS (SELECT 1 FROM user_consents c WHERE c.user_id=u.id AND c.terms_version=@terms AND c.privacy_version=@privacy)", connection);
        command.Parameters.AddWithValue("username", username); command.Parameters.AddWithValue("role", role); command.Parameters.AddWithValue("terms", TermsVersion); command.Parameters.AddWithValue("privacy", PrivacyVersion); await command.ExecuteNonQueryAsync(ct);
    }
}
