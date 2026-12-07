# Auditoria de segurança cibernética e LGPD

## Resultado

Foi criado o smoke test `scripts/cyber-lgpd-smoke-test.cjs`. Ele verifica cabeçalhos, páginas legais, CORS sem origem configurada, ausência de cookie de rastreamento sem consentimento, ausência de detalhes internos e rate limit com restante/retry.

## Controles implementados

1. **HTTPS:** produção usa redirecionamento HTTPS, HSTS e cookies Secure. O ambiente de desenvolvimento permanece HTTP local.
2. **CORS:** não existe `AllowAnyOrigin`. A política aceita somente `Cors:AllowedOrigins`; sem configuração, nenhuma origem cross-origin é aceita. Configure `Cors__AllowedOrigins__0=https://www.seudominio.com` no ambiente de produção.
3. **Cookies:** autenticação é HttpOnly, SameSite Strict e Secure em produção. Cookie de medição é HttpOnly, SameSite Lax e Secure em produção.
4. **Secrets:** não há senha em texto puro no código. Hashes locais ficam em arquivo ignorado; produção deve usar secret manager/variáveis de ambiente.
5. **Sessões:** expiração reduzida para oito horas, não persistente e sem renovação automática.
6. **RLS:** MySQL não possui RLS nativo equivalente ao PostgreSQL. O controle atual é por autorização de aplicação e separação de papéis. Na migração, use consultas parametrizadas, usuário de runtime com privilégio mínimo e filtros de proprietário; isso deve ser validado com testes de autorização.
7. **Inputs:** Data Annotations, limites globais de formulário, limites de upload e validação adicional em agendamentos.
8. **SQL injection:** a versão atual não executa SQL. Na migração MySQL, use EF Core/Connector.NET ou comandos parametrizados, nunca concatene entradas.
9. **XSS:** Razor mantém codificação padrão, CSP restringe scripts e o smoke test verifica texto malicioso no catálogo.
10. **Erros:** produção usa handler genérico em `/erro`; detalhes de exceção não são exibidos ao usuário.
11. **Política de privacidade:** disponível em `/privacidade` e no rodapé.
12. **Termos de uso:** disponível em `/termos` e no rodapé.
13. **Consentimento:** aviso permite somente essenciais ou medição; a medição não grava cookie antes da escolha.
14. **Formulários:** dados pessoais têm finalidade descrita, validação, limite de tamanho e proteção antifalsificação.
15. **Exclusão:** usuários autenticados possuem “Solicitar exclusão”; o pedido é armazenado para tratamento administrativo e a sessão é encerrada.
16. **Rastreamento:** não há cookie de publicidade; visualização individual só é registrada após consentimento de medição.

17. **Aceites de autenticação:** o servidor agora registra cada aceite válido dos Termos e da Política com usuário, perfil, versões e horário UTC em `consents.json`. Na migração MySQL, esse registro deve usar `user_consents`.

### Observação de implantação

O rate limit implementado em `RequestRateLimitMiddleware` é seguro para uma instância, informa `RateLimit-Remaining`/`Retry-After` e evita abuso básico. Em produção com múltiplas instâncias, o contador deve ser compartilhado por Redis, gateway ou WAF; caso contrário, cada instância terá uma janela independente.

## Dependências externas ainda necessárias

- Configurar certificado TLS, proxy e domínio real.
- Definir origens CORS reais, sem curinga.
- Configurar secret manager e remover credenciais locais do servidor.
- Implementar banco MySQL e autorização por usuário durante a migração.
- Substituir o `consents.json` por `user_consents` no MySQL antes de operar com múltiplas instâncias.
- Configurar logs externos, alertas, backup criptografado e processo de atendimento LGPD.
- Revisar o texto jurídico com o responsável legal/encarregado de dados antes da publicação.
