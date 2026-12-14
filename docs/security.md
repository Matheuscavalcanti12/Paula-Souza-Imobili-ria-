# Segurança — Etapa 1

## Escopo

Esta etapa reduz a exposição da API, separa contratos públicos e administrativos,
aplica antifalsificação às operações administrativas autenticadas por cookie,
restringe favoritos a imóveis publicados e adiciona tratamento seguro de exceções.

Nenhuma senha real foi alterada. A credencial local que estava em
`appsettings.Development.json` foi removida do arquivo; o ambiente deve fornecer
`ConnectionStrings__Default` por variável de ambiente ou Secret Manager.

## Contratos da API

- `PublicPropertyResponse` não contém proprietário, telefone, e-mail, endereço exato,
  status, origem ou contadores internos.
- `AdminPropertyResponse` é retornado somente por endpoint administrativo.
- `AdminPropertyRequest` restringe tamanhos, formato de e-mail e valores de status.
- Consultas públicas sempre incluem `status = 'Publicado'`.

## Autorização e CSRF

- Leitura administrativa exige o papel `Admin`.
- Criação, atualização e exclusão administrativas exigem antifalsificação.
- Favoritos só podem apontar para imóveis publicados.
- O formulário de proprietário não expõe opções de outros proprietários.

## Segredos

Configurar no ambiente, sem registrar os valores:

```text
ASPNETCORE_ENVIRONMENT=Development|Staging|Production
ConnectionStrings__Default=<segredo fornecido pelo Secret Manager>
```

A rotação da credencial PostgreSQL deve ser feita manualmente pelo responsável:

1. criar uma nova credencial com privilégios mínimos;
2. atualizar o Secret Manager/variável do ambiente;
3. reiniciar uma instância controladamente;
4. validar health/readiness e login;
5. revogar a credencial antiga após a janela de segurança.

## Limitações remanescentes

- Recuperação de senha ainda não existe e depende de armazenamento transacional de
  tokens, previsto para a etapa de consolidação PostgreSQL.
- A autorização distribuída entre múltiplas réplicas depende da consolidação da
  persistência e externalização de estado, previstas nas etapas posteriores.
- A validação de runtime deve ser executada com o ambiente autorizado.
