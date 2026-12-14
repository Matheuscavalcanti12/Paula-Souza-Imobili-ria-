# Recuperação de desastre - Etapa 5

## Health checks

- /health/live: liveness, sem dependência do PostgreSQL.
- /health/ready: readiness, valida conexão PostgreSQL com timeout de 3 segundos.
- /api/database/health: endpoint legado de diagnóstico mínimo.

Respostas de readiness não devem ser usadas como prova de integridade dos dados
ou de existência de backup válido.

## Falha do PostgreSQL

1. O load balancer deve retirar a réplica quando readiness falhar.
2. Nenhuma operação confirmada deve ser considerada concluída sem resposta de sucesso.
3. Retries devem ocorrer somente para operações idempotentes.
4. A recuperação deve validar conexão, schema, índices e integridade referencial.

## Falha de uma réplica

O relatório mensal usa lock advisory do PostgreSQL para impedir execução
simultânea entre réplicas. O lock é liberado automaticamente quando a conexão
é encerrada.

## Limitações conhecidas

- Redis, filas duráveis e workers fora do processo web ainda não foram ativados.
- O backup externo ainda depende de configuração operacional.
- Não há evidência de RTO/RPO medidos sem teste de restauração autorizado.
