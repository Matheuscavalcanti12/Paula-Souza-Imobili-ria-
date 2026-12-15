# Checkpoint de desenvolvimento — 15 de dezembro de 2026

## Retomada na estabilização final

A base é `92899b36b6f68474e64bc0e152b6ddbf239ebf28` em `checkpoint/paula-souza-distributed-storage`. O checkpoint local é `checkpoint/distributed-architecture-2026-12-15`. Confirme qualquer publicação com git ls-remote. Não presuma que a branch já existe no GitHub.

**Restrição de publicação.** A revisão encontrou uma credencial de banco em scripts legados já presentes no histórico remoto. O conteúdo corrente passou a exigir configuração externa. A remoção no snapshot não corrige a exposição histórica. Antes de publicar, tratar o incidente com autorização do responsável e validar a substituição das credenciais afetadas. Não distribuir a história ou patches que mostrem linhas removidas.

A aplicação ASP.NET Core MVC em .NET 10 usa PostgreSQL e Npgsql para catálogo, filtros, paginação, contas e operações. Os modos Web, Proxy YARP e Worker usam o mesmo projeto. As réplicas compartilham chaves de Data Protection, Redis para limites de requisição e S3 privado com autorização no backend. O provedor local permanece disponível fora do perfil distribuído. O contrato de armazenamento, o validador de chaves, a ferramenta de migração, scripts PowerShell e migrations SQL acompanham o código.

O [relatório da primeira homologação](RELATORIO_HOMOLOGACAO_DISTRIBUIDA.md) é histórico. Registra o ensaio com duas réplicas no mesmo computador, as fotos, a consistência comercial, os testes e os limites da medição. Não comprova alta disponibilidade ou capacidade máxima em produção. O [guia de escala](homologacao-escala.md) descreve o ambiente atual e prevalece sobre exemplos antigos de execução individual.

## Recuperar o código

No clone de trabalho que possui o checkpoint, use um diretório novo com a árvore Git. Isso preserva o desenvolvimento em curso sem copiar configurações privadas.

```powershell
git rev-parse checkpoint/distributed-architecture-2026-12-15
git worktree add --detach ..\PaulaSouza-recuperacao checkpoint/distributed-architecture-2026-12-15
Set-Location ..\PaulaSouza-recuperacao
dotnet restore PaulaSouza.csproj
dotnet build PaulaSouza.csproj --no-restore
dotnet build Tools/PaulaSouza.PhotoMigration/PaulaSouza.PhotoMigration.csproj
dotnet test tests/PaulaSouza.UnitTests
```

Use o SDK .NET 10 e as versões NuGet declaradas nos projetos. A compilação dispensa credenciais e fotos. Para continuar, confira os nomes com git branch --list e git ls-remote --heads origin e crie uma branch inédita com git switch -c. A política permanente de [AGENTS.md](../AGENTS.md) exige uma nova branch para cada push. Nunca publique diretamente em main ou master. Merge, PR, exclusão de branches e reescrita exigem autorização específica. Force push e deploy automático são proibidos.

## Recuperar o ambiente externo

1. Em ambiente autorizado e isolado, recuperar separadamente o backup do PostgreSQL e conferir a identidade de homologação em 127.0.0.1, porta 5434, banco paula_souza_homologacao, usuário de aplicação sem privilégios administrativos. O schema de prontidão requer 002. A migration 003 continua adiada. Não iniciar scripts legados voltados ao banco oficial. Consultar [recuperação](disaster-recovery.md) antes de qualquer restauração. O script MySQL Database/restore-check.ps1 é legado, tem redirecionamento incompatível com PowerShell e não integra esse fluxo.
2. Obter do responsável a configuração protegida para a identidade Windows de destino. A pasta indicada por Root precisa de instance.json e credentials.<usuário>.xml compatíveis com os scripts 5434. Não transportar DPAPI entre identidades ou computadores. Os padrões de alguns scripts antigos usam outros bancos e portas. Confirmar a identidade antes de executá-los.
3. Recuperar os volumes persistentes do SeaweedFS e Redis, o diretório de chaves e as permissões do ambiente, as configurações protegidas, as fotos originais e os manifestos. Usar o mesmo discriminador de aplicação apenas nas réplicas do ambiente. Reconciliar PostgreSQL, objetos, ordenação e SHA-256 antes de liberar acesso. A presença das fontes não valida sua restauração conjunta.
4. Seguir [partida distribuída](homologacao-escala.md). Validar primeiro a prontidão e depois executar os testes com a função de homologação. A suíte de concorrência insere e remove um lead sintético. O teste S3 cria e remove uma chave sintética exclusiva. Não executar esses testes contra produção.
5. Os scripts históricos de imagens em Tools exigem psql no PATH ou PAULA_SOUZA_PG_BIN e autenticação externa por PGPASSFILE ou PGPASSWORD. O histórico usa PAULA_SOUZA_KENLO_RECORDS. Não fazem parte da partida nem devem ser executados para retomar este checkpoint.

## Próxima etapa

1. Completar a instrumentação OpenTelemetry.
2. Homologar a entrega SMTP e a recuperação após falhas.
3. Validar a recuperação conjunta de PostgreSQL, S3 e chaves persistentes.
4. Realizar testes sustentados de desempenho sob autorização.
5. Validar a arquitetura em máquinas independentes.
6. Definir a redundância dos serviços compartilhados conforme os requisitos de produção.
7. Preparar hospedagem, domínio, HTTPS, monitoramento, deploy e rollback.
8. Retomar as 35 fotos ausentes apenas quando surgir uma nova fonte legítima.

O Git recupera o código e os recursos institucionais. Os dados reais, chaves, relatórios privados, capturas, backups e credenciais precisam de recuperação separada.
