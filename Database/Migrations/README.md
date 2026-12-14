# Migrations incrementais

As migrations desta pasta são versionadas e não são executadas pelo processo web.

## Procedimento obrigatório

1. Confirmar ambiente de homologação autorizado.
2. Executar backup PostgreSQL e cópia dos JSONs, fotos e chaves.
3. Consultar o schema real e comparar com a migration.
4. Executar a migration com usuário de migração.
5. Validar constraints, índices e contagens.
6. Executar importador idempotente em modo de relatório.
7. Executar importação somente após aprovação do relatório.
8. Validar a aplicação usando PostgreSQL como fonte oficial.

`002_operational_persistence.sql` não deve ser executada em produção nesta etapa.

Registros de appointments que não possuíam identificador no JSON recebem um UUID
surrogate somente durante a migração. A ausência do identificador original deve ser
registrada no relatório de migração.
