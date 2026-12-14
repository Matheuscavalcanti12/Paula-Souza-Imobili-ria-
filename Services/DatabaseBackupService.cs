using System.Diagnostics;
using Npgsql;

namespace PaulaSouza.Services;

/// <summary>Executa backups periódicos do PostgreSQL quando o pg_dump está disponível.</summary>
public sealed class DatabaseBackupService(IConfiguration configuration, ILogger<DatabaseBackupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var mode = configuration["Backups:Mode"]?.Trim().ToLowerInvariant() ?? "local-single-instance";
        if (mode is "disabled" || !configuration.GetValue("Backups:Enabled", true))
        {
            logger.LogInformation("Backup local desabilitado pela configuração.");
            return;
        }
        if (mode == "external")
        {
            logger.LogInformation("Backup local desabilitado porque o ambiente declara backup externo.");
            return;
        }
        if (mode != "local-single-instance")
        {
            throw new InvalidOperationException("Backups:Mode deve ser local-single-instance, external ou disabled.");
        }
        if (configuration.GetValue("Backups:ReplicaCount", 1) != 1)
        {
            throw new InvalidOperationException("Backup local exige uma única instância. Use Backups:Mode=external em múltiplas réplicas.");
        }
        if (string.IsNullOrWhiteSpace(configuration["Backups:Directory"]) &&
            !string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning("Backup local usa diretório padrão; configure Backups:Directory persistente.");
        }
        if (!configuration.GetValue("Backups:Enabled", true))
        {
            return;
        }
        var intervalHours = Math.Max(1, configuration.GetValue("Backups:IntervalHours", 24));
        await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(intervalHours));
        do
        {
            try { await CreateBackupAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception ex) { logger.LogError(ex, "Não foi possível gerar o backup automático do PostgreSQL."); }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task CreateBackupAsync(CancellationToken ct)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString)) return;
        var pgDump = configuration["Backups:PgDumpPath"] ?? "pg_dump";
        var folder = configuration["Backups:Directory"] ?? Path.Combine(AppContext.BaseDirectory, "Backups");
        Directory.CreateDirectory(folder);
        FileStream? backupLock = null;
        try
        {
            backupLock = new FileStream(Path.Combine(folder, ".backup.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            logger.LogInformation("Backup ignorado porque outra instância possui o lock local.");
            return;
        }
        await using var heldLock = backupLock;
        var file = Path.Combine(folder, $"paulasouza-{DateTime.UtcNow:yyyyMMdd-HHmmss}.dump");
        var cs = new NpgsqlConnectionStringBuilder(connectionString);
        var process = new Process { StartInfo = new ProcessStartInfo { FileName = pgDump, RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true } };
        process.StartInfo.ArgumentList.Add("--format=custom");
        process.StartInfo.ArgumentList.Add("--file=" + file);
        process.StartInfo.ArgumentList.Add("--host=" + cs.Host);
        process.StartInfo.ArgumentList.Add("--port=" + cs.Port);
        process.StartInfo.ArgumentList.Add("--username=" + cs.Username);
        process.StartInfo.ArgumentList.Add(cs.Database ?? "");
        if (!string.IsNullOrWhiteSpace(cs.Password)) process.StartInfo.Environment["PGPASSWORD"] = cs.Password;
        if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o pg_dump.");
        var error = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        if (process.ExitCode != 0) throw new InvalidOperationException($"pg_dump retornou código {process.ExitCode}: {error}");
        logger.LogInformation("Backup PostgreSQL criado em {File}.", file);
    }
}
