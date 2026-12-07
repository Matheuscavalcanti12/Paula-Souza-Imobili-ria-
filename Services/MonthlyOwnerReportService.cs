using System.Net;
using System.Net.Mail;
using PaulaSouza.Models;

namespace PaulaSouza.Services;

// Envia um resumo mensal somente quando o SMTP foi configurado pelo ambiente de hospedagem.
public sealed class MonthlyOwnerReportService(IPropertyRepository repo, IConfiguration config, ILogger<MonthlyOwnerReportService> logger) : BackgroundService
{
 protected override async Task ExecuteAsync(CancellationToken stoppingToken)
 {
  while(!stoppingToken.IsCancellationRequested)
  {
   if(DateTime.Now.Day==1) await SendReports(stoppingToken);
   await Task.Delay(TimeSpan.FromHours(24),stoppingToken);
  }
 }
 private async Task SendReports(CancellationToken token)
 {
  var host=config["Smtp:Host"]; var from=config["Smtp:From"]; if(string.IsNullOrWhiteSpace(host)||string.IsNullOrWhiteSpace(from)){logger.LogWarning("Relatório mensal não enviado: configure Smtp:Host e Smtp:From.");return;}
  using var client=new SmtpClient(host,config.GetValue("Smtp:Port",587)){EnableSsl=config.GetValue("Smtp:EnableSsl",true)};
  var user=config["Smtp:Username"]; var password=config["Smtp:Password"]; if(!string.IsNullOrWhiteSpace(user))client.Credentials=new NetworkCredential(user,password);
  foreach(var p in repo.GetAll().Where(x=>x.Status=="Publicado"&&!string.IsNullOrWhiteSpace(x.OwnerEmail)))
  {
   token.ThrowIfCancellationRequested();
   using var mail=new MailMessage(from,p.OwnerEmail){Subject=$"Relatório mensal do imóvel {p.Code}",Body=$"Olá, {p.OwnerName}.\n\nResumo do imóvel {p.Title} ({p.Code}):\n- Visualizações: {p.ViewCount}\n- Pessoas que visualizaram: {p.UniqueViewerCount}\n- Bairro: {p.District}\n\nA equipe Paula Souza está à disposição."};
   await client.SendMailAsync(mail,token); repo.Save(p with {LastMonthlyReportAt=DateTime.UtcNow},p.Code);
  }
 }
}
