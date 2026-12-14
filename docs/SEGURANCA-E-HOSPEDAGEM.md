# Segurança e preparação para hospedagem

## Situação da revisão

O site usa ASP.NET Core MVC e o catálogo está em JSON; não há consultas SQL na implementação atual. Caso um banco SQL seja adotado, as consultas deverão usar parâmetros e acesso com privilégios mínimos. As páginas Razor codificam os valores exibidos; não use `Html.Raw` com dados de anúncios.

Foram incluídos proteção antifalsificação nos formulários administrativos, cookies HttpOnly e SameSite, cookie Secure em produção, limite de tentativas de login por IP e por processo, mensagens genéricas de erro, cabeçalhos CSP, nosniff e proteção contra enquadramento. O aplicativo confia em cabeçalhos de proxy somente para IPs explicitamente configurados. Os arquivos de configuração de desenvolvimento, os dados, as fotos e as amostras históricas não devem acompanhar o pacote de publicação.

As imagens enviadas são limitadas por quantidade, tamanho, extensão determinada pelo conteúdo, dimensões e verificações estruturais. Essas verificações são preliminares: não equivalem a decodificar e regravar imagens nem a uma varredura antivírus. Antes de receber arquivos em produção, complete uma solução atualizada de processamento seguro e verificação de malware, preferencialmente isolada do processo web. A análise dos arquivos legados copiados também não substitui uma varredura de malware.

O login ainda não possui autenticação multifator, recuperação de conta, revogação centralizada de sessão, gestão de usuários ou proteção distribuída contra tentativas em vários IPs. A taxa em memória não protege contra ataques distribuídos nem é compartilhada entre servidores. Configure proteção no proxy ou serviço de borda, monitoramento e contas individuais; não considere esses controles uma garantia contra todos os ataques.

**A senha de demonstração foi compartilhada na conversa e não deve ser usada em produção.** Gere novas senhas independentes, configure apenas seus hashes em um gerenciador de segredos e troque qualquer credencial já compartilhada. Não registre senhas em arquivos do projeto, repositórios, imagens de contêiner ou conversas. Revise o acesso aos arquivos de configuração e às chaves.

## Armazenamento

Produção exige `Storage__Root`, um caminho absoluto para uma pasta persistente fora de `wwwroot`. Prepare antes da primeira execução:

```text
<Storage__Root>/
  data/properties.json
  uploads/                # todo o conteúdo de wwwroot/uploads da prévia atual
  keys/                   # diretório privado para chaves de proteção de dados
```

Copie o catálogo e as fotos para esse volume sem apagar os originais. O programa não inicializa automaticamente um catálogo vazio, evitando perder dados por erro de configuração. O processo precisa poder ler e escrever nesses diretórios. Conceda acesso somente à conta do serviço; mantenha o volume fora do diretório público e proteja o armazenamento e os backups com criptografia adequada. As chaves em `keys` precisam de proteção em repouso e backup: persistir arquivos de chave, por si só, não os criptografa em todas as plataformas.

O arquivo `.instance.lock` impede duas instâncias da aplicação de usar o mesmo armazenamento. Isso protege a configuração de processo único, mas não transforma JSON em banco de dados distribuído. Não edite o JSON manualmente ao mesmo tempo que o sistema estiver em execução. Para alta disponibilidade, múltiplas instâncias ou maior concorrência, migre o catálogo para um banco transacional e use consultas parametrizadas; use armazenamento persistente para fotos.

Faça backups consistentes de `data/properties.json`, `uploads` e `keys`, preferencialmente com o serviço parado ou por snapshot consistente. Mantenha cópias externas, criptografadas, com retenção e testes periódicos de restauração. O backup anterior com URLs da Kenlo não substitui o backup das fotos locais. A importação foi pontual; preços e disponibilidade precisam de atualização pela equipe.

## Configuração mínima de produção

1. Instale e mantenha atualizado o SDK/runtime .NET 10 e publique `PaulaSouza.csproj` em modo Release. O projeto `PaulaSouza.preview.csproj` usa .NET 8 e serve apenas à prévia local.
2. Prepare o volume acima e configure `ASPNETCORE_ENVIRONMENT=Production`, `Storage__Root` e `AllowedHosts` (domínio ou lista de domínios separados por ponto e vírgula, sem `*`).
3. Gere hashes com o comando `dotnet PaulaSouza.dll --gerar-hash` em terminal privado e configure, no gerenciador de segredos do servidor, `Admin__Users__0__Username` e `Admin__Users__0__PasswordHash`. Acrescente índices para outras contas. O arquivo `appsettings.Development.json` não é publicado.
4. Configure HTTPS real com certificado válido. Se houver proxy reverso, preserve o cabeçalho `Host`, restrinja o acesso direto à aplicação e configure `TrustedProxies__0` com o IP exato do proxy confiável. Somente IPs especificados podem informar o protocolo e o endereço do cliente; não confie em proxies genéricos ou cabeçalhos enviados diretamente pelo público.
5. Configure o serviço para escutar apenas na interface e porta necessárias, mantenha uma única instância, colete logs em destino protegido e configure monitoramento, limite adicional de requisições e renovação de certificados.
6. Antes da abertura ao público, teste domínio, redirecionamento HTTP para HTTPS, certificados, HSTS, domínio permitido, cookies Secure, login/logout, cadastro, upload tratado, restauração de backup e persistência após reiniciar. Publique uma política de privacidade própria e revise os fluxos de atendimento.

Em produção, a aplicação não inicia se o domínio, a conta ou o armazenamento obrigatório não estiverem configurados. O arquivo publicado não contém o catálogo nem as fotos: ambos devem ser colocados no volume persistente antes de iniciar. A instalação do certificado, a proteção de borda, o serviço de hospedagem, a política de backup e os segredos dependem do provedor escolhido e não são criados automaticamente pelo código.

## Testes locais

Após compilar a prévia, `node scripts/security-smoke-test.cjs` testa proteção antifalsificação, autenticação, cabeçalhos, limites de login, codificação de texto e rejeição de imagem inválida em dados isolados. `node scripts/production-smoke-test.cjs` simula um proxy confiável e verifica exigência do armazenamento, cookies seguros, HTTPS, filtragem de host, persistência de sessão e bloqueio de uma segunda instância. `node scripts/verificar-catalogo-local.cjs` confere as fotos do catálogo local. Esses testes são verificações automatizadas limitadas; não substituem revisão independente nem testes com o domínio e a infraestrutura reais.

## Atualizacao de arquitetura

As referencias historicas a MySQL, JSON como fonte oficial e .NET 8 devem ser
interpretadas apenas como contexto legado. A configuracao atual usa PostgreSQL,
Npgsql e .NET 10. O backup local continua habilitado durante a transicao.
