# Política permanente de versionamento

- Cada push de desenvolvimento ou checkpoint exige uma nova branch exclusiva, criada a partir do estado de trabalho autorizado. Verifique a inexistência do nome localmente e no remoto antes de criar e novamente no remoto antes de publicar.
- Nunca publique diretamente em main ou master. Nunca reutilize uma branch remota para um novo push. Nunca faça force push.
- Não faça merge, não crie Pull Request, não reescreva histórico e não exclua branches locais ou remotas sem autorização explícita específica para cada operação. Permissão para commit ou push não inclui nenhuma dessas ações.
- Nunca execute deploy automaticamente.
- Preserve alterações locais. Revise o índice e a história alcançável. Não publique credenciais, dados operacionais, fotos de imóveis, capturas privadas ou backups. Interrompa a publicação se houver exposição de credenciais vigentes. Não revogue nem rotacione credenciais por conta própria.
- Confira o remote oficial e compare o hash publicado com o commit local. Consulte docs/DEVELOPMENT_CHECKPOINT.md antes da retomada.
