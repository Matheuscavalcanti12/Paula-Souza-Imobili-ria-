# Banco de dados — Etapa 2

## Fonte oficial

O PostgreSQL passa a ser a fonte oficial planejada para leads, agendamentos,
alertas, solicitações de proprietários, histórico e pedidos de exclusão.

Os storages de runtime foram substituídos no DI por implementações PostgreSQL em
`Services/PostgresOperationalStorage.cs`. As implementações JSON antigas foram
renomeadas para classes de fallback e não são registradas pelo processo web.

## Conexões

`NpgsqlDataSource` é registrado como singleton em `Program.cs`. Os limites são
configuráveis sem segredo:

```text
Database__MinimumPoolSize=0
Database__MaximumPoolSize=100
Database__ConnectionTimeoutSeconds=15
Database__CommandTimeoutSeconds=30
```

Cada operação abre uma conexão do pool e a devolve por `using`/`await using`.

## Migration

`Database/Migrations/002_operational_persistence.sql` cria as estruturas ausentes,
adiciona revisão e prepara `appointments` para identificadores. Ela não foi
executada.

## Importação

- `scripts/validate-operational-json.ps1` valida os JSONs sem alterar dados.
- `scripts/import-operational-json.ps1` gera SQL idempotente e não aplica SQL,
  mesmo quando `-Apply` é informado nesta etapa.
- IDs existentes são preservados.
- Agendamentos sem ID original recebem UUID determinístico derivado do conteúdo;
  isso deve constar no relatório de migração.
- Os JSONs originais não são excluídos.

## Riscos pendentes

- O schema real ainda precisa ser comparado com a migration em homologação.
- A operação web não deve iniciar com a migration ausente, pois os novos storages
  dependem das tabelas e colunas adicionadas.
- A transação única entre criação de agendamento e lead ainda depende da adaptação
  do controller de captação, prevista na continuação desta etapa.

## Indices da Etapa 4

A migration 003_property_search_indexes.sql propoe indices para filtros,
ordenacao e vinculos de fotografias. Ela nao foi executada. A necessidade deve
ser confirmada com EXPLAIN (ANALYZE, BUFFERS) em homologacao.

## Pool inicial de homologaÃ§Ã£o

    Database__MinimumPoolSize=0
    Database__MaximumPoolSize=20
    Database__ConnectionTimeoutSeconds=5
    Database__CommandTimeoutSeconds=15

Esses limites preservam margem para workers, backup, migrations e administraÃ§Ã£o.

## Precedência de conexão

1. ConnectionStrings:Default fornece a conexão base.
2. Database__Host, Port, Name, Username, Password e SslMode podem completar a
   conexão quando a string base não existir.
3. Se uma variável Database__* divergir de ConnectionStrings__Default, a
   inicialização falha explicitamente.
4. Pool, timeouts e limites são sempre validados pelo factory central.
