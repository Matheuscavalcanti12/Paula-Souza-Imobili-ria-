# Plano de produção com MySQL

## Decisão

MySQL é coerente para este sistema e pode ser usado em produção. A recomendação é MySQL 8.4 LTS, InnoDB, utf8mb4, TLS e instância privada. O banco deve ser gerenciado pelo provedor ou receber rotina equivalente de atualizações, backup, monitoramento e restauração.

O projeto é .NET 10. Para a integração futura com Entity Framework Core 10, use o provedor oficial `MySql.EntityFrameworkCore` em versão estável compatível. Não misture versões de EF Core, Connector/NET e provider.

## O que foi alterado nesta etapa

| Arquivo | Alteração |
| --- | --- |
| `Services/AppointmentStorage.cs` | Agendamentos passaram a usar o volume persistente derivado de `Storage:Root`, em vez da pasta publicada. |
| `Program.cs` | Limite global de multipart/form-data, limite de valores de formulário, rate limit para formulários públicos e endpoint `/health`. |
| `Controllers/CustomerController.cs` | Rate limit no login/cadastro e limites de tamanho para credenciais. |
| `Controllers/OwnerController.cs` | Rate limit no login e limites de tamanho para credenciais. |
| `Controllers/HomeController.cs` | Rate limit para agendamentos e envio de solicitação de proprietário. |
| `Controllers/AdminController.cs` | Paginação no cálculo da listagem administrativa, com 25 imóveis por página. |
| `Database/001_initial_schema.sql` | Esquema MySQL para Identity, usuários, roles, imóveis, fotos, favoritos, leads, agendamentos, solicitações e auditoria. |
| `Database/backup-mysql.ps1` | Rotina de backup lógico com `mysqldump`. |
| `Database/restore-check.ps1` | Rotina de teste de restauração em instância isolada. |

## O que ainda não foi ativado no runtime

O aplicativo ainda lê e grava JSON. O arquivo SQL é a base versionada para a migração, mas não é seguro ativar somente parte da persistência. A próxima etapa deve:

1. instalar o provider MySQL e Entity Framework Core;
2. criar `ApplicationDbContext` com ASP.NET Core Identity;
3. implementar repositórios MySQL para imóveis, fotos, leads, agendamentos e solicitações;
4. importar os JSON em uma transação controlada;
5. comparar contagens, códigos, status, favoritos, leads e fotos;
6. fazer um período de leitura somente no banco;
7. trocar o runtime para o banco;
8. manter o JSON original como backup imutável até a validação final.

O aceite de Termos/Política é registrado no PostgreSQL em `user_consents`. As demais gravações operacionais que ainda usam arquivos locais devem ser migradas antes de executar múltiplas instâncias; arquivos JSON não fornecem concorrência distribuída nem alta disponibilidade.

## Autenticação planejada

A tabela `users` foi preparada para senha com hash, confirmação de e-mail, lockout, MFA e controle de sessão. Os papéis `Admin`, `Customer` e `Owner` ficam em `roles`/`user_roles`.

A implementação atual ainda usa configuração e JSON para autenticar. Portanto, recuperação de senha, confirmação de e-mail, MFA e gestão individual de contas só devem ser considerados concluídos após a substituição dos controllers pelo `UserManager`/`SignInManager` do Identity e a configuração real de um remetente SMTP ou serviço transacional de e-mail.

## Backups

- Banco: backup diário completo + binlogs para recuperação ponto-a-ponto.
- Fotos: snapshot ou versionamento do armazenamento de objetos/volume persistente.
- Chaves Data Protection: cópia criptografada e acessível por todas as instâncias.
- Retenção: definir prazo conforme finalidade e LGPD.
- Teste: restaurar mensalmente em ambiente isolado e executar consultas de sanidade.

## Critérios de aceite antes de publicar

- Nenhuma gravação operacional em diretório efêmero.
- Dois processos podem atender requisições sem sobrescrever dados.
- Login, confirmação de e-mail, recuperação e MFA testados.
- Todas as rotas administrativas exigem papel correto.
- Backups restaurados com sucesso.
- Logs e alertas recebidos fora do servidor web.
- Endpoint `/health` monitorado, sem expor segredos.
- Política de privacidade, retenção, exclusão/correção e consentimento revisados.

## Aviso de documento legado

Este documento nao define a arquitetura atual. O runtime atual usa PostgreSQL,
Npgsql 8.0.6 e .NET 10. Consulte docs/database.md e Database/Migrations.
