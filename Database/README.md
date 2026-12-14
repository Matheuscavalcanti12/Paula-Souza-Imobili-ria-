# Banco de dados de produção

Esta pasta contém o esquema inicial recomendado para MySQL 8.4 LTS e os procedimentos operacionais de backup/restauração.

## Compatibilidade

MySQL é uma opção coerente para produção. O projeto usa .NET 10; para a futura integração por Entity Framework Core, prefira o provedor oficial `MySql.EntityFrameworkCore` compatível com EF Core 10. A conexão deve usar TLS, usuário próprio da aplicação e privilégios mínimos. Não use `root` na aplicação.

## Ordem de implantação

1. Crie uma instância MySQL 8.4 LTS privada, sem expor a porta 3306 à internet.
2. Crie banco e usuário exclusivos:

```sql
CREATE DATABASE paula_souza CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
CREATE USER 'paula_app'@'10.%' IDENTIFIED BY 'troque-por-um-segredo-forte';
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, REFERENCES ON paula_souza.* TO 'paula_app'@'10.%';
FLUSH PRIVILEGES;
```

3. Execute `001_initial_schema.sql` com um usuário de migração.
4. Configure a aplicação com `ConnectionStrings__Default` em um gerenciador de segredos.
5. Migre os dados JSON com um comando idempotente e valide contagens, códigos e fotos antes de desativar o JSON.
6. Só depois remova os repositórios JSON da aplicação.

## Decisão de migração

O código atual ainda usa os repositórios JSON para o catálogo e operações. O esquema foi criado de forma compatível com a migração, mas a aplicação não deve ser apontada para o banco até que os repositórios sejam substituídos e os dados validados. Isso evita gravar metade dos dados em JSON e metade no banco.

## Segurança e operação

- Use InnoDB em todas as tabelas.
- Conceda acesso somente à rede privada da aplicação.
- Armazene a senha em secret manager, nunca em `appsettings` versionado.
- Faça backup diário completo e binlogs para recuperação ponto-a-ponto.
- Teste mensalmente a restauração em uma instância isolada.
- Criptografe backups e limite o acesso aos dados pessoais.
- Mantenha uma conta de migração separada da conta de runtime.

## Referências técnicas

- [MySQL 8.4 LTS](https://dev.mysql.com/doc/refman/8.4/en/mysql-releases.html)
- [MySQL Connector/NET e EF Core](https://dev.mysql.com/doc/connector-net/en/connector-net-entity-framework.html)
- [Pacote MySql.EntityFrameworkCore](https://www.nuget.org/packages/MySql.EntityFrameworkCore)

## Nota de arquitetura atual

Este README substitui as instrucoes historicas de MySQL. O runtime atual usa
PostgreSQL com Npgsql 8.0.6 em .NET 10. As migrations oficiais estao em
Database/Migrations e nao sao executadas automaticamente.
