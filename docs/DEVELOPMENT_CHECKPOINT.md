# Development Checkpoint — Paula Souza

## Objetivo

Registrar uma versão intermediária recuperável do Sistema Paula Souza, preservando o estado atual de desenvolvimento sem publicar uma versão de produção, executar deploy, aplicar migrations ou alterar o layout.

## Estado confirmado

- Aplicação ASP.NET Core MVC direcionada a .NET 10.
- PostgreSQL é a fonte de dados planejada e o runtime exige uma conexão configurada externamente.
- `NpgsqlDataSource` centraliza pool, timeouts e conexão.
- O armazenamento local continua sendo o provedor padrão de objetos.
- A implementação compatível com S3 está presente, mas não foi homologada nem ativada para produção.
- Health checks separados de liveness e readiness estão presentes.
- Worker mensal usa lock advisory do PostgreSQL para evitar execução duplicada entre instâncias.
- As migrations `002_operational_persistence` e `003_property_search_indexes` permanecem no estado atual e não foram aplicadas automaticamente.
- O layout, as views, os estilos, os scripts visuais e os vínculos de fotografias foram preservados nesta etapa.

## Componentes preservados

- API pública com filtros, paginação e respostas sem campos administrativos.
- Persistência PostgreSQL para catálogo e operações graduais.
- `IObjectStorage`, `LocalObjectStorage`, `S3CompatibleObjectStorage` e `StorageKeyValidator`.
- Manifesto somente leitura de fotografias com caminho, tamanho, SHA-256 e ordenação.
- Scripts de importação/validação, backup, restore, homologação e medição.
- Testes unitários, de segurança, integração e concorrência.
- Recursos institucionais estáticos necessários ao layout.

## Segurança e dados fora do Git

Não fazem parte do checkpoint: senhas, connection strings reais, credenciais, tokens, chaves DPAPI/Data Protection, certificados privados, dados pessoais, dados operacionais, dumps, backups, logs, uploads, fotografias operacionais e arquivos de configuração da máquina.

O `.gitignore` é mantido somente no workspace local e não deve ser adicionado ao commit. As exclusões locais também estão em `.git/info/exclude`. O conteúdo efetivamente staged deve ser sempre revisado antes do commit.

As credenciais devem ser fornecidas por variáveis de ambiente, Secret Manager ou User Secrets. Nenhuma credencial real é necessária para compilar o código.

## Dependências e configuração externa

Restore dos projetos:

```powershell
dotnet restore PaulaSouza.csproj
Get-ChildItem tests -Filter *.csproj -Recurse | ForEach-Object { dotnet restore $_.FullName }
```

O banco pode ser configurado por `ConnectionStrings__Default` ou por `Database__Host`, `Database__Port`, `Database__Name`, `Database__Username`, `Database__Password` e `Database__SslMode`. Pool e timeouts usam as propriedades `Database__MinimumPoolSize`, `Database__MaximumPoolSize`, `Database__ConnectionTimeoutSeconds` e `Database__CommandTimeoutSeconds`.

Para o armazenamento local, manter `ObjectStorage__Provider=Local` e configurar `ObjectStorage__Root` para um diretório externo ao repositório. Para S3, somente configurar o provedor após homologar endpoint, bucket, política de acesso, criptografia e credenciais externas.

## Validações executadas

- Restore do projeto principal e dos quatro projetos de testes: concluído.
- Build Release da aplicação principal: concluído com 0 erros e 12 avisos de nullable/parâmetro não utilizado.
- Testes unitários: 3 aprovados.
- Teste sintético de manifesto de fotografias: 7 aprovados.
- Parser PowerShell: scripts válidos, exceto `Database/restore-check.ps1`, que usa redirecionamento `<` incompatível com a sintaxe PowerShell.
- Testes de integração, segurança e concorrência: compilados, mas não executados com sucesso por ausência de `PAULASOUZA_HOMOLOG_CONNECTION`.
- Nenhum teste usou a porta oficial 5432.
- Nenhuma migration, restore, carga, backup ou alteração de infraestrutura foi executada.
- Gitleaks não estava instalado; foi feita varredura manual sanitizada de nomes, assinaturas de segredo, arquivos rastreados e conteúdo staged.

## Recuperação

Em um clone limpo, usar a branch do checkpoint publicada no GitHub e executar:

```powershell
git clone --branch checkpoint/paula-souza-distributed-storage <URL_DO_REPOSITORIO> SistemaPaulaSouza
cd SistemaPaulaSouza
dotnet restore PaulaSouza.csproj
dotnet build PaulaSouza.csproj --configuration Release
```

Depois, fornecer a conexão PostgreSQL e o diretório externo de objetos por configuração segura antes de iniciar:

```powershell
$env:ConnectionStrings__Default = '<connection-string-for-authorized-environment>'
$env:ObjectStorage__Provider = 'Local'
$env:ObjectStorage__Root = '<external-runtime-storage-root>'
dotnet run --project PaulaSouza.csproj
```

O placeholder acima não é uma credencial e deve ser substituído somente no ambiente autorizado. A recuperação integral com dados reais exige backup externo do PostgreSQL, backup externo de fotografias, manifesto externo e credenciais fornecidas por mecanismo seguro.

## Pendências conhecidas

- Homologar PostgreSQL isolado em `127.0.0.1:5434` e executar os testes dependentes de `PAULASOUZA_HOMOLOG_CONNECTION`.
- Validar a migration 003 com `EXPLAIN (ANALYZE, BUFFERS)` antes de aplicá-la.
- Corrigir o fluxo de restauração do script `Database/restore-check.ps1` em uma alteração específica.
- Homologar S3, migração segura de objetos e as 35 referências de fotografias ausentes.
- Evoluir pool/backpressure, Redis, cache distribuído, rate limiting distribuído, workers independentes, filas duráveis, Data Protection compartilhado, OpenTelemetry, Docker, YARP, múltiplas instâncias e testes de carga/failover.

## Continuidade

O desenvolvimento deve continuar a partir da branch deste checkpoint. Nenhum merge, pull request, deploy ou alteração na `main`/ `master` faz parte desta etapa.
