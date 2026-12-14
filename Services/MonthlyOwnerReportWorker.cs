using System.Net;
using System.Net.Mail;
using Npgsql;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

// Worker seguro para múltiplas réplicas: somente uma instância executa o ciclo mensal.
public sealed class MonthlyOwnerReportWorker(
    IPropertyRepository repo,
    IConfiguration config,
    NpgsqlDataSource dataSource,
    ILogger<MonthlyOwnerReportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (DateTime.UtcNow.Day == 1)
                await SendReportsOnceAsync(stoppingToken);

            await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
        }
    }

    private async Task SendReportsOnceAsync(CancellationToken token)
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

            foreach (var property in repo.GetAll().Where(x =>
                         x.Status == "Publicado" && !string.IsNullOrWhiteSpace(x.OwnerEmail)))
            {
                token.ThrowIfCancellationRequested();
                using var mail = new MailMessage(
                    from,
                    property.OwnerEmail,
                    $"Relatório mensal do imóvel {property.Code}",
                    $"Olá, {property.OwnerName}.\n\nResumo do imóvel {property.Title} ({property.Code}):\n" +
                    $"- Visualizações: {property.ViewCount}\n" +
                    $"- Pessoas que visualizaram: {property.UniqueViewerCount}\n" +
                    $"- Bairro: {property.District}\n");
                await client.SendMailAsync(mail, token);
                repo.Save(property with { LastMonthlyReportAt = DateTime.UtcNow }, property.Code);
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
