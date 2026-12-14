# Backup e restauração - Etapa 5

## Estado atual

- O backup local dentro do processo web permanece implementado em DatabaseBackupService.
- A execução permanece habilitada por padrão para não remover o único mecanismo
  disponível durante a transição.
- O backup local não é considerado mecanismo oficial de produção.
- Nenhum backup ou restauração foi executado nesta etapa.

## Mecanismo externo recomendado

O responsável pela operação deve executar pg_dump fora do processo web, em host
ou job controlado, com:

- credencial sem permissão de DDL destrutivo;
- arquivo protegido e criptografado;
- retenção definida por ambiente;
- cópia externa ao servidor da aplicação;
- monitoramento de sucesso e falha;
- teste periódico de restauração em banco isolado.

O backup deve incluir o PostgreSQL, os objetos de fotografia e as chaves Data
Protection. JSONs legados devem ser preservados enquanto a consolidação não for
validada.

## Procedimento de restauração

1. Isolar um ambiente de restauração.
2. Restaurar o PostgreSQL em instância separada.
3. Restaurar objetos e chaves sem substituir produção.
4. Executar validações de contagem, integridade e checksum.
5. Validar login, antifalsificação, fotografias e operações críticas.
6. Registrar o resultado antes de qualquer decisão de recuperação.

## Configuração

Backups__Enabled=true
Backups__Mode=local-single-instance
Backups__ReplicaCount=1
Backups__PgDumpPath=<definido pelo ambiente>
Backups__Directory=<somente para execução controlada>

Modos aceitos:

- local-single-instance: backup local funcional, com uma instância e lock de arquivo;
- external: o processo web não executa pg_dump;
- disabled: backup local explicitamente desativado.
