using System.Net;
using System.Net.Mail;
using Npgsql;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

// O lock serializa consumidores. A confirmação SMTP e o banco não são uma transação.
public sealed class MonthlyOwnerReportWorker(
    IPropertyRepository repo,
    IConfiguration config,
    IHostApplicationLifetime lifetime,
    NpgsqlDataSource dataSource,
    ILogger<MonthlyOwnerReportWorker> logger,
    OperationalTelemetry telemetry) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var trial = config["Reports:TrialCode"];
        if (trial != null)
        {
            var db = new NpgsqlConnectionStringBuilder(dataSource.ConnectionString);
            if (db.Host != "127.0.0.1" || db.Port != 5434 || db.Database != "paula_souza_homologacao" ||
                config["ProcessRole"] != "Worker" ||
                (!string.IsNullOrEmpty(config["Smtp:Host"]) && !config.GetValue<bool>("Reports:TrialSmtp")) ||
                !System.Text.RegularExpressions.Regex.IsMatch(trial, @"^SCALE-[A-F0-9]{12}$"))
                throw new InvalidOperationException("Ensaio restrito à homologação.");
        }
        while (!stoppingToken.IsCancellationRequested)
        {
            if (trial != null || DateTime.UtcNow.Day == 1)
            {
                for (int attempt = 1; attempt <= 3; attempt++)
                {
                    try { await SendReportsOnceAsync(trial, stoppingToken); break; }
                    catch (Exception ex) when (ex is IOException or NpgsqlException or SmtpException)
                    {
                        telemetry.CountWorkerRetry();
                        telemetry.CountSmtpFailure();
                        logger.LogWarning("Falha mensal {Type} tentativa {Attempt}", ex.GetType().Name, attempt);
                        if (attempt == 3 || trial == null) break;
                        await Task.Delay(TimeSpan.FromSeconds(attempt), stoppingToken);
                    }
                }
            }
            if (trial != null) { lifetime.StopApplication(); return; }

            await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
        }
    }

    private async Task SendReportsOnceAsync(string? trial, CancellationToken token)
    {
        await using var lockConnection = await dataSource.OpenConnectionAsync(token);
        await using var lockCommand = new NpgsqlCommand(
            "SELECT pg_try_advisory_lock(hashtext('paulasouza.monthly-owner-report'))",
            lockConnection);
        var acquired = Convert.ToBoolean(await lockCommand.ExecuteScalarAsync(token));
        if (!acquired)
        {
            logger.LogInformation("Relatório mensal ignorado nesta instância; outra réplica possui o lock.");
            return;
        }

        try
        {
            var host = config["Smtp:Host"];
            var from = config["Smtp:From"];
            if (trial != null && config.GetValue<bool>("Reports:TrialSmtp"))
            {
                if (!string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Ensaio SMTP restrito ao Mailpit local.");
                logger.LogInformation("Ensaio SMTP local habilitado.");
            }
            else if (trial != null)
            {
                host = "localhost";
                from = "trial@example.invalid";
                logger.LogInformation("Ensaio adquiriu lock.");
                await Task.Delay(Math.Clamp(config.GetValue<int>("Reports:TrialDelayMs"), 0, 30000), token);
            }
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
            {
                logger.LogWarning("Relatório mensal não enviado: SMTP não configurado.");
                return;
            }

            using var client = new SmtpClient(host, config.GetValue("Smtp:Port", 587))
            {
                EnableSsl = config.GetValue("Smtp:EnableSsl", true)
            };
            var user = config["Smtp:Username"];
            if (!string.IsNullOrWhiteSpace(user))
                client.Credentials = new NetworkCredential(user, config["Smtp:Password"]);

            var now = DateTime.UtcNow;
            var month = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            foreach (var property in repo.GetAll().Where(x =>
                         (trial == null ? x.Status == "Publicado" : x.Code == trial && x.OwnerEmail.EndsWith("@example.invalid", StringComparison.OrdinalIgnoreCase))
                         && !string.IsNullOrWhiteSpace(x.OwnerEmail) && !(x.LastMonthlyReportAt >= month)))
            {
                token.ThrowIfCancellationRequested();
                telemetry.CountSmtpAttempt();
                using var mail = new MailMessage(
                    from,
                    property.OwnerEmail,
                    $"Relatório mensal do imóvel {property.Code}",
                    $"Olá, {property.OwnerName}.\n\nResumo do imóvel {property.Title} ({property.Code}):\n" +
                    $"- Visualizações: {property.ViewCount}\n" +
                    $"- Pessoas que visualizaram: {property.UniqueViewerCount}\n" +
                    $"- Bairro: {property.District}\n");
                if (trial == null || config.GetValue<bool>("Reports:TrialSmtp")) await client.SendMailAsync(mail, token);
                else
                {
                    var folder = Path.Combine(config["Storage:Root"]!, "trial-reports");
                    Directory.CreateDirectory(folder);
                    var file = Path.Combine(folder, $"{trial}-{month:yyyyMM}.txt");
                    if (!File.Exists(file))
                    {
                        await File.WriteAllTextAsync(file + ".tmp", mail.Body, token);
                        File.Move(file + ".tmp", file);
                    }
                }
                await using var mark = new NpgsqlCommand(
                    "UPDATE properties SET last_monthly_report_at=@now WHERE code=@code AND (last_monthly_report_at IS NULL OR last_monthly_report_at<@month)", lockConnection);
                mark.Parameters.AddWithValue("code", property.Code);
                mark.Parameters.AddWithValue("month", month);
                mark.Parameters.AddWithValue("now", now);
                logger.LogInformation("Relatórios mensais confirmados {Count}", await mark.ExecuteNonQueryAsync(token));
                telemetry.CountWorkerCompleted();
            }
        }
        finally
        {
            await using var unlockCommand = new NpgsqlCommand(
                "SELECT pg_advisory_unlock(hashtext('paulasouza.monthly-owner-report'))",
                lockConnection);
            await unlockCommand.ExecuteScalarAsync(token);
        }
    }
}
