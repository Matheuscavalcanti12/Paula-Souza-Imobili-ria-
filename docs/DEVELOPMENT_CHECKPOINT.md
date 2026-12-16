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

## Registro do checkpoint operacional da Etapa 4 — 16/12/2026

Este registro preserva o estado local autorizado após o encerramento operacional da Etapa 4 e antes da auditoria geral de segurança. A publicação prevista é exclusivamente na branch inédita `checkpoint/etapa4-operacional-2026-12-16`, sem Pull Request, merge, deploy, force push ou alteração de branches anteriores. O ponto de partida foi `checkpoint/distributed-architecture-2026-12-15` no commit `c89a04ba72c234ecc3c0b0ce699faf7f7b4417c9`; o hash do checkpoint publicado deve ser obtido pelo commit remoto da nova branch.

### Evidências operacionais registradas

- Infraestrutura: YARP 5180, Backend A 5181, Backend B 5182, Worker 5183, PostgreSQL de homologação 5434, Redis 6384, SeaweedFS 8333 e Mailpit 1025/8025.
- YARP, os dois backends e o worker tiveram liveness e readiness aprovadas.
- Medição do operador: 30 segundos, concorrência 4, 1.608 requisições, 0 erros, 53,6 requisições/segundo, 804 requisições em cada backend, p50 62,97 ms, p95 114,13 ms e p99 182,03 ms. Isso não representa a capacidade máxima do sistema.
- Última regressão do operador: 10 testes descobertos, 8 aprovados, 0 reprovados e 2 ignorados em 4 projetos. Os ignorados foram `PrivateBucketPreservesBytesAndRejectsOverwrite` e `RestoredDatabaseMatchesSyntheticS3ObjectByKeyAndSha256`; não são classificados como aprovados.
- As evidências acima são registro operacional informado pelo operador e não substituem as validações limpas executadas neste ciclo.

### Conteúdo preservado e validações

O checkpoint inclui as alterações legítimas de Etapa 4 em telemetria operacional, worker, armazenamento S3 compatível, composição de homologação, scripts de partida/medição, testes de recuperação integrada e documentação técnica. Layout, Views Razor, recursos institucionais, fotos operacionais e dados comerciais não foram alterados nem copiados para o GitHub.

O relatório final deve registrar os resultados realmente executados de restore, build, testes, validação Docker Compose, sintaxe dos scripts, varredura de segredos e clone independente. Testes ignorados, bloqueados por configuração externa ou não executados não devem ser declarados aprovados.

### Dados externos protegidos

A recuperação integral exige, fora do repositório, backup externo do PostgreSQL, fotos originais, objetos SeaweedFS, manifestos de integridade, volumes/configuração protegida do Redis, chaves de Data Protection, credenciais DPAPI e variáveis/segredos fornecidos por mecanismo autorizado. Esses dados não devem ser adicionados à branch. O PostgreSQL oficial na porta 5432 não deve ser acessado; a homologação usa 5434. Nenhuma senha, DPAPI, credencial ou migration foi alterada ou executada neste checkpoint.

### Pendências para a retomada

- Auditoria geral de segurança, somente após este checkpoint.
- Recuperação integrada PostgreSQL + S3 + Data Protection e validação funcional na porta 5185.
- OpenTelemetry centralizado, cenários SMTP restantes e comparação controlada de desempenho.
- Distribuição entre máquinas independentes e redundância dos serviços compartilhados.
- Homologação S3, migração segura dos arquivos e investigação das 35 referências de fotografias originalmente ausentes.
- Pool de conexões, backpressure, Redis/cache distribuído, rate limiting distribuído, workers independentes, filas duráveis, Docker, YARP/load balancer, múltiplas instâncias e testes de carga/failover.
