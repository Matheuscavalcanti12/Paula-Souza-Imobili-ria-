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
