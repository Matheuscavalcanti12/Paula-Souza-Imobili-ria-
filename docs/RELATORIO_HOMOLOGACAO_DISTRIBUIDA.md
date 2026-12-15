# Homologação distribuída do Sistema Paula Souza

> Registro histórico da primeira homologação, anterior à preparação do checkpoint. Os PIDs, hash do binário e medições abaixo são daquela execução. O versionamento não repetiu a migração, o failover ou a carga. Veja [continuidade e recuperação](DEVELOPMENT_CHECKPOINT.md).

## A. Resumo executivo

**Aprovada a operação local com duas réplicas para os fluxos ensaiados.** A homologação começou com três objetos de teste no SeaweedFS e respostas 404 para fotos do catálogo. Terminou com as 6.234 fotografias originais disponíveis no bucket privado. As 6.231 disponíveis de imóveis publicados foram verificadas pelo conteúdo em cada uma das três portas. A vitrine carregou as 12 capas. As 35 referências sem arquivo continuam separadas.

As réplicas compartilharam autenticação, antiforgery, autorização de imagens, rascunho e edição. O worker recuperou um trabalho sintético. O gateway não repetiu uma escrita interrompida. Os nove testes automatizados passaram. No ensaio leve, páginas passaram de 10,35 para 11,37 respostas válidas/s. A comparação tem uma única rodada por cenário.

A aprovação se restringe ao computador de homologação. Persistem limites de recuperação de SMTP, disponibilidade dos serviços compartilhados e proteção em repouso. Não houve mudança de layout, publicação, operação no banco 5432, migration 003, alteração de credenciais preexistentes ou edição de vínculos reais.

## B. Identidade da execução

- Execução em 15/12/2026, aproximadamente 19h19–19h43, horário de São Paulo. Cópia em lote das 19h22min39s às 19h26min12s. Carga das 19h36min11s às 19h37min28s. Reprodução final das 21 rotas e prontidão das quatro portas às 19h42, sem falhas.
- Branch `checkpoint/paula-souza-distributed-storage`, base `92899b36b6f68474e64bc0e152b6ddbf239ebf28`. Árvore já modificada, incluindo projetos, serviços, Compose, ferramenta e scripts. Alterações mantidas sem commit. A base sozinha não reproduz o binário local.
- .NET 10, SDK 10.0.405, Npgsql 8.0.6. DLL Debug 1.0.0.0, SHA-256 final `EA117E1C0D29B03F229E69629EF7A201BED3261B8C48AC3FE7AC9A2556F59671`. Compilação final com 10 avisos e zero erros.
- Windows, Intel Core i5-1235U, 12 processadores lógicos, 7,73 GiB de RAM utilizável, aproximadamente 823 MiB livres na primeira leitura. Docker Desktop Linux, Engine 29.10.2, Compose 5.8.1. Aplicações, gerador de tráfego, banco e contêineres compartilham a máquina.
- Escuta local. YARP 5180 PID 16124, A 5181 PID 15344, B 5182 PID 20124, worker 5183 PID 27576 na checagem final. Portas transitórias 5184 e 5185 para disputa e falhas. Banco `paula_souza_homologacao` em 127.0.0.1:5434 com função de aplicação. Redis 6384 com senha, SeaweedFS 4.57 em 8333 com assinatura S3 e acesso por caminho. Sem credenciais em argumentos do serviço.
- Development local com chaves em diretório próprio e discriminador `PaulaSouza.Scale5434`. Essa mudança separa o perfil anterior e exige novo login para cookies antigos. Permissões NTFS verificadas após retirar uma leitura herdada adicional nas pastas keys e secrets. Acesso restante para usuário da execução, SYSTEM e administradores. O XML das chaves não é cifrado. Nenhuma alteração no DPAPI.
- Evidências indicadas por nome de arquivo estão em `%LOCALAPPDATA%\PaulaSouza\Scale5434\validation`, salvo indicação específica. O diretório contém informações operacionais privadas e deve permanecer fora do Git.

## C. Fotografias

**Diagnóstico.** Os dois processos usavam S3, endpoint HTTP de loopback, assinatura us-east-1, ForcePathStyle e bucket privado `ps-synthetic`. O nome foi mantido para não trocar o destino. A listagem inicial continha apenas três sondas. O HTML solicitava caminhos como `/uploads/migracao-kenlo/<chave>.jpg`. YARP, A e B devolveram 404 para a mesma capa. A amostra real passou nas três portas após a cópia. O prefixo do manifesto funcionou ao retirar somente a barra inicial da chave S3. Não foi necessário abrir o bucket.

Havia problemas adicionais. A rota antiga tentava arquivos locais e não verificava publicação. A ordenação da vitrine consultava arquivos da máquina. No primeiro teste visual cinco capas da vitrine não carregaram. A rota S3 agora consulta o PostgreSQL antes de abrir o objeto, nega acesso não autorizado com 404, impede cache público e não usa o disco como alternativa. Imagens geradas pelo cadastro também podem estar na raiz S3, com nomes restritos. A vitrine prioriza imóveis cuja primeira foto existe, com cache de existência por um minuto. Não troca a principal nem a ordem da galeria. O cache não concede acesso.

**Identidade e transferência.** Foram comparados o manifesto corrigido, a exportação validada e um resumo ordenado calculado no banco sobre IDs, código, chave, posição e publicação. Zero diferenças. A mesma conferência após a execução, excluído o rascunho sintético desta rodada, manteve o resumo. Essa conferência de correspondência é distinta do SHA-256 do conteúdo. A origem foi `C:\PaulaSouzaInfra\Homologacao\AppStorage\wwwroot\uploads`. Havia 291,1 GiB livres para 764.627.890 bytes. A ferramenta existente usou quatro operações concorrentes, streaming, arquivo temporário, verificação após PUT e recusa de divergências. Mantidos os originais.

| Indicador | Resultado |
|---|---:|
| Referências originais no PostgreSQL | 6.269 |
| Publicadas / inativas | 6.266 / 3 |
| Físicas validadas / faltantes | 6.234 / 35 em 9 imóveis |
| Dry-run planejadas / já existentes reais | 6.234 / 0 |
| Amostra real / verificações HTTP da amostra | 4 / 12 |
| Lote completo, novas / já presentes | 6.230 / 4 |
| Total real copiado / SHA-256 verificados | 6.234 / 6.234 |
| Segunda execução, iguais / novos | 6.234 / 0 |
| Conflitos / falhas de transferência | 0 / 0 |
| Publicadas com arquivo | 6.231 |
| Objetos finais | 6.239, incluindo 3 sondas e 2 imagens sintéticas do cadastro |

| Entrada | 200 com assinatura, MIME, tamanho e SHA-256 válidos | 404 esperados | Outros erros |
|---|---:|---:|---:|
| A | 6.231 | 35 ausentes + 3 inativas | 0 |
| B | 6.231 | 35 ausentes + 3 inativas | 0 |
| YARP | 6.231, sendo 3.118 por A e 3.113 por B | 35 ausentes + 3 inativas | 0 |

O validador usou três consumidores, sem seguir redirecionamentos. HTML não passaria na verificação. GET anônimo direto no S3 retornou 403. Os 18.693 GET positivos foram executados na versão com autorização de imagens. Após as mudanças de vitrine, diagnóstico e limite de retentativas, foram refeitas as 21 verificações de rotas, as capturas e a suíte automatizada com o binário final. Não se repetiu o lote HTTP inteiro.

Evidências em `dry.json`, `sampleResult.json`, `copy.json`, `repeat.json`, `missing.json`, `http518{0,1,2}.json`, `negative518{0,1,2}.json` e `visual.json`. As 35 ausências não foram investigadas novamente nem substituídas. O anúncio sem arquivo pode continuar mostrando a indicação existente de foto indisponível.

## D. Testes funcionais e segurança

Pré-condições comuns incluem perfil 5434, bucket privado e usuários sintéticos distintos. As páginas de administração e proprietário foram acessadas com cookies reais, sem seguir redirecionamentos. A identidade foi conferida por papéis, dados privativos e acesso às fotos do titular. O nome de login não é impresso em todas as páginas.

| ID e objetivo | Pré-condição | Instância e método | Esperado | Obtido | Evidência | Status |
|---|---|---|---|---|---|---|
| D01 Login admin | Token de B | POST A, GET B | Sessão admin utilizável | 302 de login, cookie e formulário 200 em B | business.json | APROVADO |
| D02 Login proprietário | Token de A | POST B, GET A | Acesso do titular | 302, cookie, formulário e fotos de seu rascunho | business.json | APROVADO |
| D03 Antiforgery | Admin autenticado | POST B | Recusar ausência de token | 400, com token de A aceitou o cadastro | business.json | APROVADO |
| D04 Separação de papéis | Sessões opostas | GET A e B | Negar painel alheio | 302 em ambas, sem conteúdo protegido | business.json | APROVADO |
| D05 Cadastro e upload | Rascunho sintético, duas PNG | POST B, GET A | Ler título, segunda PNG como capa | 302, 200, bytes e ordem conferidos | business.json | APROVADO |
| D06 Edição | Mesmo rascunho | POST A, GET B | Novo título, mesma galeria | 302, 200, duas imagens na mesma ordem | business.json | APROVADO |
| D07 Isolamento | Titular, outro proprietário, admin e anônimo | GET A e B | Apenas titular e admin | 200 com bytes corretos, demais 404 para ambas as imagens | business.json | APROVADO |
| D08 Logout | Segundo proprietário | GET A, POST B, GET A | Expirar cookie | 302, cookie limpo, novo acesso 302 | logout.json | APROVADO |
| D09 Chaves persistentes | Cookies anteriores ao reinício | GET A, B e YARP | Acesso sem relogar | Formulários e título sintético presentes após troca de PIDs | finalRoutes.json | APROVADO |
| D10 Vitrine, catálogo, venda e locação | Catálogo original | GET A, B e YARP | Conteúdo e imagens | 12 destaques, 532 imagens no HTML da lista, 459 venda, 101 locação por entrada | finalRoutes.json | APROVADO |
| D11 Detalhe e galeria | Imóvel com 15 fotos | GET A, B e YARP | Capa e sequência do manifesto | 16 elementos incluindo repetição da capa, ordem exata | finalRoutes.json, visual.json | APROVADO |
| D12 Áreas restritas | Admin e titular | GET A, B e YARP | Formulários autenticados | Seis respostas 200 com marcadores internos | finalRoutes.json | APROVADO |
| D13 Acesso direto | Sem assinatura | GET S3 | Recusar objeto privado | 403 | S3StorageTests e verificação real | APROVADO |
| D14 Redis indisponível | Processo isolado | POST 5185 login | Falhar fechado | 503, 5,24 s, corpo vazio | deps.txt | APROVADO |
| D15 S3 indisponível | Processo isolado | GET 5185 foto | Erro finito | Primeiro excedeu 24 s. Com uma retentativa, 503 em 4,81 s | s3-recheck.txt | APROVADO |
| D16 Banco indisponível | Processo isolado | GET 5185 catálogo | Indisponibilidade sem detalhes | 503 em 2,10 s, corpo vazio | deps.txt | APROVADO |
| D17 Recuperação | Configuração normal restaurada | GET 5185 | Prontidão e objeto válidos | 200 em 27 e 78 ms | s3-recheck.txt | APROVADO |
| D18 Revogação de cópia antiga do cookie | Logout já feito | GET | Revogação no servidor | Não há ensaio de reutilização de cookie copiado | D08 cobre apenas o navegador | NÃO EXECUTADO |

As falhas usaram um processo de teste com uma dependência apontada para porta local indisponível, sem parar os serviços compartilhados. As três sondagens de prontidão devolveram 503 em 2,19–2,26 s. A recuperação foi por reinício com configuração correta. Não se afirma reconexão a quente. As verificações de telas usaram Edge isolado, rede externa bloqueada, sem consentimento de analytics. A listagem carrega sob demanda, por isso o navegador não descarregou o catálogo todo.

## E. Comparação de carga

Node 24 com fetch local e dois clientes em ciclo fechado. Cada cliente aguardou 120 ms após cada resposta. Aquecimento de 3 s e janela de 8 s por perfil, com conclusão das operações pendentes. A ordem foi uma réplica, depois duas. Mesmos dados, limites, proxy e sequências de rotas. Páginas alternaram início, catálogo, venda, locação e detalhe. Fotos alternaram dez objetos com SHA-256. Leituras autenticadas alternaram edição administrativa e formulário de proprietário, conferindo conteúdo. A carga oferecida depende da resposta nesse modelo. Não houve carga de escrita contínua.

Critérios fixados antes da medição foram zero erros e rejeições, p95 até 1.000 ms em páginas, 500 ms em imagens e 750 ms em leituras autenticadas. Os seis perfis atenderam aos critérios.

| Indicador | Uma instância | Duas instâncias | Variação |
|---|---:|---:|---:|
| Páginas oferecidas e atendidas, req/s | 10,35 / 10,35 | 11,37 / 11,37 | +9,8% |
| Páginas p50 / p95 / p99, ms | 63,4 / 140,3 / 196,7 | 43,2 / 97,0 / 181,4 | −20,2 / −43,3 / −15,3 |
| Fotos oferecidas e atendidas, req/s | 12,12 / 12,12 | 13,45 / 13,45 | +10,9% |
| Fotos p50 / p95 / p99, ms | 31,8 / 76,1 / 137,1 | 20,9 / 39,2 / 59,0 | −10,9 / −36,9 / −78,1 |
| Autenticadas oferecidas e atendidas, req/s | 10,64 / 10,64 | 11,58 / 11,58 | +8,9% |
| Autenticadas p50 / p95 / p99, ms | 55,7 / 100,3 / 127,2 | 43,6 / 75,4 / 98,2 | −12,1 / −24,9 / −29,0 |
| Requisições válidas / oferecidas | 268 / 268 | 295 / 295 | +27 |
| HTTP 5xx / 429 / inválidas | 0 / 0 / 0 | 0 / 0 / 0 | 0 |
| CPU web média por perfil, páginas / fotos / autenticadas | 8,75% / 4,59% / 4,46% | 8,02% / 1,68% / 3,69% | −0,73 / −2,91 / −0,77 p.p. |
| Maior memória residente por backend, MiB | A 193,6 | A 183,5 e B 190,5 | Soma dos máximos +180,4 |
| Conexões PG observadas, pico incluindo worker | 4 | 6 | +2 |
| Distribuição A / B | 268 / 0 | 147 / 148 | 49,8% / 50,2% no par |

Cálculo de ganho com valores sem arredondar, (vazão de duas / vazão de uma − 1) × 100. CPU derivada de tempo do processo dividido por tempo observado e 12 processadores lógicos. Amostras de processos e pg_stat_activity com pausa de 350 ms entre coletas. Na carga de páginas com duas instâncias, CPU A 1,73%, B 6,29%, proxy 0,47% e worker 0,10%. RAM do proxy até 78,8 MiB e worker até 77,5 MiB entre cenários. A soma de máximos individuais não mede pico simultâneo. O cliente teve até duas requisições ativas. Os dados completos estão em `one-stats.json`, `two-stats.json`, `one-resources.json` e `two-resources.json`.

**Interpretação.** Houve aumento observado de vazão útil e redução de 30,9% no p95 das páginas, com divisão equilibrada. O ensaio curto em ordem fixa sofre influência de JIT, caches e outros processos. Não estabelece causalidade, capacidade máxima, saturação nem ganho em servidores distintos. A espera do cliente limita a demanda e os percentis extremos têm poucas observações.

**Pool e pressão.** O registro singleton ativo usa DynamicPostgresDataSourceFactory. Há um NpgsqlDataSource por processo com banco, um pool em A, um em B e um no worker. O proxy não abre pool. Mínimo 0 e máximo 8 por processo, abertura 5 s e comando 15 s, com prazo próprio de 3 s no comando de prontidão. Orçamento máximo de 24 conexões para os três processos, de 100 configuradas. Restam 76 teóricas antes de reservas, administração e outros clientes. Reserva de planejamento de 10 para administração deixa 66 para outras demandas, sem alterar parâmetros do servidor. Observados até 3 em A, 2 em B e 1 no worker, sem evidência de esgotamento. A amostragem não exclui picos menores que o intervalo.

São seis requisições concorrentes e duas em fila FIFO por backend, exceto saúde. Com dois processos, até 12 em serviço e quatro em espera, sem coordenador global de concorrência. O ensaio anterior em `artifacts/scale5434/validation.txt` usou 36 GET simultâneos de login em uma porta. Cada uma das 28 rejeições foi HTTP 429 por esgotamento dos seis lugares e duas vagas de fila. A regra Redis por IP incide em POST e não explica esses GET. Existem também janelas locais nas ações anotadas. O novo ensaio não justificou elevar limites.

**Observabilidade.** A medição reutilizou Activity/W3C do .NET, Server-Timing de prontidão restrito a Development, estatísticas de processo, amostras do banco, contagem de status e logs do worker. Trace de entrada preservado nas 21 combinações. Exemplos de ping Redis e listagem S3 em A, 3,41 e 8,00 ms, e em B, 2,54 e 4,54 ms. São sondagens, não percentis das operações. Sem coletor novo. A correlação por spans individuais de PostgreSQL, S3 e Redis e a exportação OpenTelemetry contínua não foram demonstradas.

## F. Failover

YARP usa RoundRobin sem afinidade. Verificação ativa de prontidão a cada 2 s, limite de 1 s e uma falha para exclusão. Política passiva TransportFailureRate com reativação de 5 s. Conexão limitada a 3 s, inatividade a 30 s. Readiness web cobre banco, Redis e listagem S3. Worker verifica banco. O proxy encaminha cookies e os backends aceitam encaminhamento via loopback configurado. Os testes confirmaram trace e sessão. Não foi isolado o efeito da política passiva nem ensaiada uma cadeia de proxies externos.

A única nova tentativa explícita exige GET ou HEAD sem corpo, outra réplica disponível, erro de transporte Request, resposta ainda não iniciada e cliente conectado. POST, PUT, PATCH e DELETE não passam por esse caminho. Não há repetição em erro HTTP de negócio.

| Réplica e rota | Total | Falhas / novas tentativas | Recuperação e resultado |
|---|---:|---:|---|
| B interrompida, GET /conta/favoritos.json, evidência anterior | 16 | 0 / 1 | Primeiro 200 aos 226 ms, leitura com troca demorou cerca de 2,2 s adicionais |
| A interrompida, mesma rota, evidência anterior | 12 | 0 / 1 | Primeiro 200 aos 2,10 s, demais respostas pela B |
| A interrompida, POST /admin/salvar | 1 | 1 / 0 | 502 real. A escrita bloqueada foi revertida, título original e duas fotos preservados |
| B fora, POST agendamento e cadastro pelo proxy | 2 | 0 / 0 | A respondeu 302 a ambos, uma visita, um lead e uma conta |

Na escrita, uma transação de controle reteve a linha do único rascunho sintético. A consulta de bloqueios identificou a réplica executando o INSERT com atualização em conflito. O processo foi interrompido antes do commit. A conferência encontrou um imóvel, duas fotos e título anterior. Para o agendamento, apenas o rascunho de teste foi publicado temporariamente e voltou ao estado anterior. O retorno ao balanceamento foi verificado por 147 e 148 respostas válidas. Não foi cronometrada a reinclusão exata nem testada perda da resposta após commit. Não se infere idempotência geral de escritas.

Evidências em `interruption.json`, `sales.txt`, `business.json`, `artifacts/scale5434/failover-retry.txt` e `artifacts/scale5434/failover-5181.txt`. Os GET são da rodada anterior. O ensaio desta rodada concentrou-se no POST.

## G. Worker

O trabalho comercial encontrado é o relatório mensal. O serviço de backup existente ficou desabilitado e não foi executado. O ensaio restringiu o disparo ao processo Worker, ao banco 5434 local, a código de teste e domínio reservado, com SMTP ausente. A saída foi um arquivo local determinístico por competência, sem contato externo.

| Etapa | Resultado |
|---|---|
| Tarefas distintas / concluídas / recuperadas | 1 / 1 / 1 |
| Disputa 5183 e 5184 | Um advisory lock concedido, concorrente ignorou o ciclo |
| Interrupção do detentor | Data de conclusão permaneceu nula e duas fotos preservadas |
| Falha local injetada | Três IOException registradas, tentativa inicial e duas repetições, sem marcar sucesso |
| Retomada explícita após remover bloqueio | Um relatório, uma data persistida e duas fotos |
| Segundo consumidor após sucesso | Um arquivo sem mudança de horário, zero duplicações observadas |

Evidência em `worker.txt` e arquivo sintético em `%LOCALAPPDATA%\PaulaSouza\Scale5434\trial-reports`. O worker agora atualiza exclusivamente last_monthly_report_at. A gravação completa anterior reconstruía as linhas de fotos. A trava não garante exatamente uma vez. As retentativas aceleradas e o arquivo local pertencem ao ensaio. A execução normal ainda depende do ciclo do primeiro dia UTC, do SMTP e de confirmação posterior no banco. Perda de processo após entrega externa continua ambígua. Não foi criada fila adicional.

## H. Testes automatizados

Execução final por Run-HomologationTests.ps1, com variáveis de integração S3 fornecidas apenas ao processo. Totais do executor, sem filtro. O teste S3 integra a linha de integração e não é somado novamente.

| Projeto | Descobertos | Executados | Aprovados | Reprovados | Ignorados | Duração reportada | Saída |
|---|---:|---:|---:|---:|---:|---:|---:|
| PaulaSouza.UnitTests | 3 | 3 | 3 | 0 | 0 | 341 ms | 0 |
| PaulaSouza.IntegrationTests, inclui S3 | 4 | 4 | 4 | 0 | 0 | 1 s | 0 |
| PaulaSouza.SecurityTests | 1 | 1 | 1 | 0 | 0 | 712 ms | 0 |
| PaulaSouza.ConcurrencyTests | 1 | 1 | 1 | 0 | 0 | 909 ms | 0 |
| Total | 9 | 9 | 9 | 0 | 0 | cerca de 2,96 s somados, sem builds | 0 |

Evidência em `final-tests.txt`. Os ensaios HTTP, de processo e de navegador são adicionais e não inflam o total xUnit.

## I. Arquivos modificados

A tabela distingue a implementação consolidada nesta rodada dos arquivos já alterados ao iniciar. Rollback significa reverter manualmente apenas o trecho indicado em ambiente parado e recompilar. Não restaurar a árvore inteira. Não apagar o bucket nem reativar a rota antiga sobre dados reais.

| Arquivo | Motivo, correção e impacto | Teste | Reversão específica |
|---|---|---|---|
| Program.cs | Autenticar antes de /uploads, verificar publicação, titular ou admin no banco, isolar provedor, limitar retry S3, habilitar política passiva e rastreio | C, D07, D15, F | Desativar a entrada de fotos antes de reverter o ramo e as opções |
| Controllers/HomeController.cs | Priorizar capas existentes no S3 e evitar consulta ao disco na vitrine | D10, visual | Retirar a classificação S3 e seu cache, preservando as views |
| Controllers/AdminController.cs | Remover valores de formulário dos avisos de validação | D05–D06 e revisão de logs | Reverter o trecho mantendo a sanitização |
| Middleware/ApiExceptionMiddleware.cs | Converter indisponibilidade de dependência em 503 sem detalhes antes do início da resposta | D14–D17 | Reverter o tratamento após isolar rotas afetadas |
| Services/MonthlyOwnerReportWorker.cs | Evitar regravação de fotos, persistir competência, ensaiar disputa e interrupção sem SMTP | G | Parar worker e retirar modo de ensaio, mantendo atualização pontual |
| Services/SharedStorageHealthCheck.cs | Acrescentar tempos de Redis e S3 à prontidão local | D14–D17, E | Retirar cronômetro, cabeçalho e acessor HTTP |
| Tools/PaulaSouza.PhotoMigration/Program.cs | Definir MIME e registrar falhas de transporte por item mantendo retomada | C | Reverter mudanças do CLI sem alterar objetos |
| appsettings.Proxy.json | Adicionar política passiva e prazo de inatividade | E, F | Remover apenas os dois blocos e reiniciar YARP |
| scripts/homologacao/Start-Scale.ps1 | Isolar aplicação, timeout, ensaios de worker e indisponibilidade | D, F, G | Retirar parâmetros experimentais com portas transitórias desligadas |
| docs/homologacao-escala.md | Corrigir o escopo do bucket, que agora contém fotos reais | C | Manter alerta de dados reais se revisar o texto |
| docs/RELATORIO_HOMOLOGACAO_DISTRIBUIDA.md | Consolidar evidências e limites | A–K | Arquivar a versão substituída |

Preexistiam alterações em PaulaSouza.csproj, PaulaSouza.preview.csproj, Services/CatalogStorage.cs, Services/RequestRateLimitService.cs, Services/S3CompatibleObjectStorage.cs, scripts/homologacao/Start-HomologPostgres.ps1, docker-compose.s3-homologacao.yml, projeto da ferramenta, investigação de referências e testes S3. Foram preservadas. Não há mudança de Razor, CSS, JavaScript, imagens do layout ou schema nesta rodada. As permissões locais de leitura de keys e secrets foram restringidas sem alterar o conteúdo. Uma eventual restauração de ACL deve respeitar a identidade que executa a homologação.

## J. Pendências reais

| Classe | Evidência e limite |
|---|---|
| Bloqueio para execução distribuída | Nenhum bloqueio observado para duas réplicas na mesma máquina nos fluxos testados. A recuperação das 35 referências permanece bloqueada pela ausência dos originais, sem impedir a operação das demais |
| Bloqueio para publicação em produção | Host, gateway, PostgreSQL, Redis, SeaweedFS e diretório de chaves ainda são pontos únicos de falha. O perfil HTTP Development e as chaves sem cifragem em repouso destinam-se à máquina local |
| Bloqueio para publicação em produção | SMTP e persistência não formam transação. Não há prova de recuperação automática após perda do ciclo mensal ou depois de enviar e antes de confirmar. A falha de escrita após commit também não foi ensaiada |
| Melhoria futura não bloqueante | Medição em hosts separados e rodadas alternadas se for necessário dimensionar capacidade. A rodada atual não mede teto nem significância |
| Melhoria futura não bloqueante | Exportação de spans por dependência e medição contínua de espera do pool se forem necessárias para diagnosticar saturação. Nesta rodada não houve esgotamento observado |

Foram mantidos na base isolada os usuários e registros sintéticos de teste, incluindo um rascunho com duas imagens. O acervo real não foi limpo ou reclassificado. Nenhum identificador dessas contas é necessário neste documento.

## K. Endereços e evidências finais

- [Entrada local](http://127.0.0.1:5180) e [prontidão do gateway](http://127.0.0.1:5180/health/ready). A, B e worker responderam Healthy nas portas 5181, 5182 e 5183. Contêineres Redis e SeaweedFS saudáveis, publicados só em 127.0.0.1. Banco 5434 disponível.
- Pasta operacional `%LOCALAPPDATA%\PaulaSouza\Scale5434\validation`. Doze capturas com nomes `desktop-home.png`, `desktop-lista.png`, `desktop-detalhe.png`, `mobile-home.png`, `mobile-lista.png`, `mobile-detalhe.png` e as seis variantes com sufixo `-photos.png`. Viewports 1440 × 960 e 390 × 844. As capturas ficam fora do repositório.
- Manifesto e exportação em `C:\PaulaSouzaInfra\Homologacao-5434\reports`, arquivos `photo-manifest-corrected.json` e `photo-references.json`. A lista de ausências está em `validation\missing.json`. Não publicar os arquivos operacionais.

Para repetir no computador provisionado, use PowerShell na raiz, com a mesma identidade Windows. A [partida local](homologacao-escala.md) é necessária apenas se os serviços estiverem parados. O arquivo local reproduce.ps1 reúne os comandos dos ensaios, lê as configurações externas e exige a sessão sintética ainda válida para rotas autenticadas. Execute em processo separado. Os comandos de fotos e verificação fazem leituras completas. A comparação de capacidade para e restaura apenas a réplica B.

```powershell
$dir = "$env:LOCALAPPDATA\PaulaSouza\Scale5434\validation"
powershell -NoProfile -File "$dir\reproduce.ps1" -Check routes
powershell -NoProfile -File "$dir\reproduce.ps1" -Check visual
powershell -NoProfile -File "$dir\reproduce.ps1" -Check tests
powershell -NoProfile -File "$dir\reproduce.ps1" -Check verify
powershell -NoProfile -File "$dir\reproduce.ps1" -Check photos
powershell -NoProfile -File "$dir\reproduce.ps1" -Check capacity
```

Para falhas isoladas, iniciar apenas uma sonda por vez com `.\scripts\homologacao\Start-Scale.ps1 -Ports 5185 -Offline S3`, substituindo S3 por Redis ou Postgres conforme o caso. Conferir o PID retornado e a porta antes de parar a sonda. Para disputa de worker, usar um novo rascunho sintético com código de teste e endereço reservado, substituindo temporariamente o processo 5183 pelo modo TrialCode com TrialDelayMs e iniciando o mesmo TrialCode em 5184. O relatório já marcado não volta a ser gerado na mesma competência. Os cenários de interrupção exigem controle explícito de PID e não são disparados pelo comando de testes automatizados.
