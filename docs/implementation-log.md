# Registro de implementação

## Etapa 1 — Segurança crítica

**Status:** implementada parcialmente e validada por inspeção/build pendente.

### Alterações realizadas

- Separação entre respostas públicas e administrativas da API.
- Filtro obrigatório de imóveis publicados nas consultas públicas.
- Restrição de tamanho e formato nos campos administrativos.
- Antifalsificação nos endpoints administrativos da API.
- Bloqueio de favoritos para imóveis não publicados.
- Restrição das opções exibidas na área do proprietário aos registros do próprio usuário.
- Middleware de `ProblemDetails` para falhas não tratadas da API.
- Remoção da credencial local do arquivo de desenvolvimento.
- Smoke test automatizado de contrato e autorização criado em `tests/Security`.

### Não realizado nesta etapa

- Rotação da senha real do PostgreSQL.
- Migration ou alteração de schema.
- Recuperação de senha.
- Atualização para .NET 10, pois o SDK disponível é .NET 8.0.426.
- Instalação de dependências ou execução contra banco real.
- Alteração de layout, identidade visual, imóveis ou fotografias.

## Etapa 2 - Consolidacao PostgreSQL

**Status:** implementacao preparada; aplicacao em banco pendente de homologacao autorizada.

- `NpgsqlDataSource` singleton com pool e timeouts configuraveis.
- Storages PostgreSQL para as persistencias operacionais.
- Transacao unica para captacao conjunta de agendamento e lead.
- Migration incremental e scripts de validacao/importacao idempotente preparados.
- Nenhuma migration, importacao ou alteracao de dados foi executada.

## Etapa 3 - Catalogo e fotografias

**Status:** inventario e manifesto de migracao preparados; integracao S3 e thumbnails pendentes de dependencias e autorizacao.

- Criado manifesto somente leitura com caminho, tamanho, checksum SHA-256 e ordenacao.
- Preservados os arquivos fisicos e os vinculos existentes.
- Confirmado que os vinculos oficiais devem ser validados por property_photos, sem aproximacao visual.
- Documentadas divergencias, requisitos de Object Storage, CDN, quarentena e objetos orfaos.
- Nenhuma fotografia foi movida, substituida, excluida ou associada automaticamente.

## Etapa 4 - Desempenho e resiliencia

**Status:** primeira alteracao isolada preparada; migration de indices pendente
de homologacao.

- Criada a migration 003_property_search_indexes.sql para filtros, ordenacao e
  vinculos de fotografias.
- Confirmado que a API ja usa paginacao e filtros SQL, com limite maximo de 100
  registros.
- Identificado que as paginas MVC ainda materializam o catalogo por GetAll();
  essa refatoracao permanece pendente para uma alteracao especifica e testavel.
- Rate limiting continua local em memoria; Redis distribuido nao foi ativado.
- Nenhuma migration, carga, infraestrutura ou teste contra producao foi executado.

## Etapa 5 - Workers, backups e observabilidade

**Status:** implementação parcial validada por build; backups externos, filas
duráveis e OpenTelemetry permanecem pendentes de infraestrutura autorizada.

- Novo worker mensal com lock advisory PostgreSQL para execução única entre réplicas.
- Backup dentro do processo web permanece funcional por padrão durante a transição;
  a desativação depende de backup externo comprovado.
- Adicionados health checks separados para liveness e readiness.
- Criados os documentos de backup, restauração e recuperação de desastre.
- Nenhum backup, restore, migration, carga ou alteração de infraestrutura foi executado.
