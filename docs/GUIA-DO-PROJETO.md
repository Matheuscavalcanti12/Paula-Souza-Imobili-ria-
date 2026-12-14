# Guia de manutenção

Este projeto usa ASP.NET Core MVC. O site público e a área administrativa são partes da mesma aplicação. Os anúncios ficam em `Data/properties.json`; as fotos ficam em `wwwroot/uploads`. Os dois precisam ser preservados juntos em backups e na hospedagem.

## Onde fazer cada alteração

| Local | Responsabilidade |
| --- | --- |
| `Program.cs` | Configura serviços, autenticação, cultura brasileira, arquivos estáticos e rotas. |
| `Controllers/HomeController.cs` | Seleciona imóveis publicados e aplica filtros do site público. |
| `Controllers/AdminController.cs` | Controla login, painel administrativo, cadastro, edição e upload de fotos. |
| `Models/Property.cs` | Define os dados persistidos de um imóvel e os dados enviados às páginas do catálogo. |
| `Models/PropertyForm.cs` | Define os campos e as regras de validação do formulário de cadastro. |
| `Services/PropertyRepository.cs` | Lê e grava o catálogo JSON, com bloqueio dentro de um único processo. |
| `Views/Home` | Contém as páginas públicas: início, busca, detalhes e contato. |
| `Views/Admin` | Contém as páginas de login, painel e formulário administrativo. |
| `Views/Shared` | Contém o layout e os componentes reutilizados, como busca e cartões. |
| `wwwroot/css/site.css` | Define os estilos visuais e as regras para diferentes tamanhos de tela. |
| `wwwroot/js/site.js` | Controla menu, galeria, cópia de link e imagem alternativa. |
| `wwwroot/images` | Guarda imagens de identidade visual e imagens alternativas. |
| `wwwroot/uploads` | Guarda as fotos dos imóveis; não é uma pasta descartável. |
| `Properties/launchSettings.json` | Configura a prévia de desenvolvimento, incluindo a porta padrão. |
| `scripts` | Contém ferramentas de verificação e migração; não são chamadas durante a navegação normal. |
| `scripts/inspecao` | Contém ferramentas usadas para examinar as amostras históricas do site anterior. |
| `Data/kenlo-importacao/amostras` | Guarda as três amostras HTML usadas na inspeção histórica; não são páginas usadas pelo site. |
| `PaulaSouza.csproj` | Define o projeto principal, direcionado ao .NET 10. |
| `PaulaSouza.preview.csproj` | Permite a prévia com o SDK .NET 8 disponível neste computador. |
| `appsettings.Development.json` | Configuração local de desenvolvimento, incluindo hashes de acesso; não compartilhe o arquivo publicamente. |

Os arquivos de código receberam comentários de orientação. JSON não aceita comentários no formato usado pelo projeto, por isso seus campos são explicados aqui em vez de receber texto que impediria a leitura. Imagens, cópias históricas e arquivos gerados também não precisam ser alterados para conter comentários.

## Fluxo de um imóvel

1. O administrador entra em `/admin/login` e preenche o formulário em `/admin/novo`.
2. `PropertyForm` valida os campos; `AdminController` verifica os arquivos enviados e monta um `Property`.
3. O repositório salva o anúncio em `Data/properties.json`. As fotos enviadas vão para `wwwroot/uploads`.
4. Se o estado for **Publicado**, o `HomeController` inclui o imóvel no site. Rascunhos ficam apenas no painel.
5. A edição recupera o registro existente pelo código e preserva as fotos anteriores.

Cada imóvel tem um código único. O campo `price` igual a zero significa preço sob consulta; `parking` igual a -1 significa vagas não informadas. Em anúncios com venda e locação, `additionalPurpose` e `rentPrice` guardam a locação adicional. Os caminhos de `photos` apontam para arquivos públicos locais.

## Cuidados ao reorganizar

O endereço `/uploads/...` corresponde à pasta `wwwroot/uploads`. Mover uma foto sem atualizar seu caminho em `properties.json` quebra a imagem no site. O mesmo vale para os caminhos de CSS, JavaScript e imagens referenciados nas páginas. O arquivo `Data/properties.json` é lido diretamente pelo repositório; movê-lo exige alterar a configuração do repositório e garantir que ele seja incluído na publicação.

As pastas `bin` e `obj` são geradas pela compilação, e as páginas históricas em `Data/kenlo-importacao` e `Data/kenlo-importacao-conferencia` não são consultadas pelo site. Antes de remover qualquer material histórico, confirme se a equipe não precisa dele para auditoria ou para repetir a importação. Não apague os backups nem `wwwroot/uploads` pensando que são arquivos temporários.

## Verificação

Com o SDK apropriado, execute `dotnet build PaulaSouza.preview.csproj` para a prévia .NET 8 ou `dotnet build PaulaSouza.csproj` com o SDK .NET 10. `node scripts/verificar-catalogo-local.cjs` verifica os caminhos de fotos e códigos. O teste isolado de login e cadastro pode ser executado a partir da raiz com `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/admin-smoke-test.ps1`; ele cria uma cópia temporária do catálogo para o teste.

O uso de JSON permite rodar o protótipo sem banco de dados, mas o bloqueio atual protege apenas um processo. Para vários administradores em produção, banco de dados, armazenamento persistente de fotos, controle de acesso e backups são mais seguros para evitar conflitos e perda de dados.

## Atualizacao de arquitetura

As referencias historicas a properties.json, repositarios JSON e .NET 8 neste
guia nao descrevem o runtime atual. O catalogo operacional usa PostgreSQL,
NpgsqlDataSource e .NET 10; migrations e validacoes estao documentadas em
docs/database.md e Database/Migrations.
