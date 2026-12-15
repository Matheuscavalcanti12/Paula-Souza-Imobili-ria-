# Escala local com PostgreSQL 5434

O endereço de entrada é http://127.0.0.1:5180. O YARP alterna entre 5181 e 5182 e consulta /health/ready a cada dois segundos. Se a conexão falhar antes de iniciar a resposta, o proxy tenta outra réplica uma vez para GET e HEAD sem corpo. Escritas não são repetidas. O cabeçalho X-Instance identifica a réplica em Development.

O processo 5183 hospeda os workers e expõe somente a prontidão. O perfil local desativa backup e SMTP. O worker mensal mantém o advisory lock PostgreSQL existente. O pool permite até oito conexões por processo, inclusive no worker. Cada réplica web admite seis requisições simultâneas e duas em fila. O Redis controla as janelas por IP para login e formulários. As chaves do Data Protection ficam no diretório keys compartilhado pela mesma identidade Windows.

## Retomar neste computador

Execute na raiz do projeto. Preserve os arquivos já provisionados em %LOCALAPPDATA%\PaulaSouza\Scale5434. A pasta secrets contém s3.json e redis.conf e não deve ser copiada para o repositório. O bucket privado ps-synthetic fica no volume persistente seaweed. O Redis usa o volume Docker ps5434_redis-data com AOF.

```powershell
$base = "$env:LOCALAPPDATA\PaulaSouza\Scale5434"
$env:PAULA_SOUZA_S3_DATA = "$base\seaweed"
$env:PAULA_SOUZA_SECRETS = "$base\secrets"
docker compose -p ps5434 -f docker-compose.s3-homologacao.yml up -d --wait
& 'C:\Program Files\PostgreSQL\19\bin\pg_isready.exe' -h 127.0.0.1 -p 5434 -d paula_souza_homologacao
```

Se a instância estiver parada, use o script existente com os dois parâmetros explícitos.

```powershell
.\scripts\homologacao\Start-HomologPostgres.ps1 -Root C:\PaulaSouzaInfra\Homologacao-5434 -Port 5434
```

Com as portas livres, compile e inicie os processos. Para restaurar somente uma réplica, use por exemplo o parâmetro `-Ports 5182` no script de partida. Os PIDs ficam em logs dentro da pasta local. Confira o processo proprietário da porta antes de encerrar qualquer PID.

```powershell
dotnet build PaulaSouza.csproj
.\scripts\homologacao\Start-Scale.ps1
Invoke-WebRequest -UseBasicParsing http://127.0.0.1:5180/health/ready
```

## Configuração externa e réplicas

No Windows, indique os diretórios por `-Base` e `-Root` em Start-Scale.ps1. Use a pasta Base para keys, data, uploads, logs, secrets e seaweed. Em Root ficam metadados e credenciais da instância 5434. Crie os arquivos locais de secrets fora do Git com leitura restrita. Os exemplos abaixo mostram somente a estrutura. Substitua os marcadores por valores autorizados em um mecanismo seguro, sem registrar segredos nos comandos. Não sobrescreva os arquivos de um ambiente já configurado.

`secrets/s3.json`, com acesso restrito ao bucket existente

```json
{
  "identities": [{
    "name": "homologacao",
    "credentials": [{ "accessKey": "<ACCESS_KEY>", "secretKey": "<SECRET_KEY>" }],
    "actions": ["Read:ps-synthetic", "Write:ps-synthetic", "List:ps-synthetic"]
  }]
}
```

`secrets/redis.conf`, com senha aleatória de alta entropia sem espaços ou vírgulas

```text
requirepass <REDIS_PASSWORD>
protected-mode yes
appendonly yes
maxmemory 128mb
maxmemory-policy noeviction
```

O Compose lê PAULA_SOUZA_S3_DATA e PAULA_SOUZA_SECRETS. O inicializador preenche ConnectionStrings__Default, ConnectionStrings__Redis, ObjectStorage__Endpoint, ObjectStorage__Bucket, ObjectStorage__AccessKey e ObjectStorage__SecretKey no ambiente dos processos. Storage__Shared exige S3 e Redis. O bucket precisa existir, permanecer privado e conter os objetos restaurados. Verifique a configuração com `docker compose -p ps5434 -f docker-compose.s3-homologacao.yml config -q`. Não publique as portas fora do loopback.

Para acrescentar uma réplica além das duas predefinidas, use o mesmo binário com ProcessRole Web, InstanceId único, uma porta livre, chaves e discriminador do ambiente, segredos externos e limites revisados. Não use as portas experimentais do script. Confirme /health/ready antes de adicionar um destino em ReverseProxy.Clusters.web.Destinations de appsettings.Proxy.json. Valide a distribuição. Para retirar, remova o destino, aguarde o término das requisições e pare apenas o PID confirmado da réplica. O worker não entra no balanceamento. Recalcule o orçamento de conexões a cada alteração.

## Escopo da validação

Os relatórios locais em artifacts/scale5434 registram a migração de bytes aleatórios, o teste negativo de hash, os dois backends e a troca de réplica. O arquivo failover.txt documenta o 502 anterior à correção. O arquivo failover-retry.txt registra o novo ensaio com a réplica 5182 desligada. Os tempos em milissegundos são acumulados desde a interrupção.

Para repetir somente o teste S3, use as mesmas variáveis da ferramenta de migração em um processo PowerShell dedicado.

```powershell
$c = (Get-Content "$base\secrets\s3.json" -Raw | ConvertFrom-Json).identities[0].credentials[0]
$env:OBJECT_STORAGE_S3_ENDPOINT = 'http://127.0.0.1:8333'
$env:OBJECT_STORAGE_S3_BUCKET = 'ps-synthetic'
$env:OBJECT_STORAGE_S3_ACCESS_KEY = $c.accessKey
$env:OBJECT_STORAGE_S3_SECRET_KEY = $c.secretKey
dotnet test tests/PaulaSouza.IntegrationTests --filter FullyQualifiedName~S3StorageTests
```

O perfil usa HTTP local e uma pasta de chaves do mesmo host. Apesar do nome histórico ps-synthetic, o bucket privado contém também as fotografias reais de homologação. Nunca limpe esse bucket para repetir um teste. A aplicação consulta a publicação e as permissões antes de abrir o objeto em /uploads. O teste automatizado remove somente a própria chave aleatória. Não use este perfil para publicar o sistema. Consulte o [relatório consolidado](RELATORIO_HOMOLOGACAO_DISTRIBUIDA.md) para resultados e limitações.
