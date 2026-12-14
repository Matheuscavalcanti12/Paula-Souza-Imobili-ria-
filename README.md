# Paula Souza — protótipo MVC

## Executar no Windows
1. Instale o SDK .NET 10 em https://dotnet.microsoft.com/download/dotnet/10.0 e o VS Code. A extensão C# Dev Kit é opcional.
2. Extraia o ZIP e abra a pasta PaulaSouza no VS Code.
3. No terminal: `dotnet --version`, `dotnet restore`, `dotnet build`, `dotnet run`.
4. Abra http://localhost:5080. Para editar com recarga, encerre com Ctrl+C e use `dotnet watch run`.

## Estrutura
- Controllers: rotas e filtros MVC.
- Models: contrato de imóvel e catálogo.
- Services: interface e implementação de leitura JSON; ponto de substituição por SQL Server/API.
- Data: catálogo de imóveis em properties.json; mantenha códigos únicos e preserve os backups.
- Views/Home: início, busca, detalhes e contato.
- Views/Shared: layout, formulário de busca e cartões reutilizáveis.
- wwwroot/css, js, images: estilos, interações e ilustrações SVG locais.
- Properties: configuração de execução local.
- Program.cs: configuração MVC e injeção de dependências.
- PaulaSouza.csproj: projeto .NET 10.

## Testes manuais sugeridos
- Abrir início, buscar Venda e Casa; conferir resultados.
- Buscar CA0390-PAWX sem outros filtros; conferir casa à venda.
- Buscar bairro sem acento; testar filtros de preço e busca sem resultado.
- Abrir detalhes, conferir fotografias locais, copiar link e testar menu em tela estreita.
- Conferir links oficiais sem enviar formulários reais.

## Limites / antes de publicar

O catálogo é uma cópia pontual e deve ser mantido pela equipe. Antes de publicar, configure hospedagem com armazenamento persistente, HTTPS, contas administrativas individuais, backups e revise segurança, acessibilidade, redirecionamentos e privacidade. O atendimento via WhatsApp não é uma reserva confirmada. Não inclua dados pessoais de proprietários no JSON público.

## Área administrativa (prévia local)
O cadastro permite salvar rascunhos e publicar imediatamente no catálogo desta aplicação. Os dados são gravados em `Data/properties.json` e as fotos em `wwwroot/uploads`. Crie backups dos dois diretórios. Esta implementação usa arquivos locais e foi feita para um único processo; não use múltiplas instâncias ou armazenamento temporário sem migrar para banco de dados e armazenamento persistente.

Nenhuma conta padrão é criada. Para configurar uma conta local, gere um hash em um terminal privado usando `dotnet run --project PaulaSouza.csproj -- --gerar-hash` (na prévia com SDK 8, use `PaulaSouza.preview.csproj`). A senha não aparece enquanto é digitada no terminal interativo; não a compartilhe nem inclua senha ou hash no código. Em seguida, no PowerShell, configure na sessão que iniciará o servidor:

```powershell
$env:Admin__Users__0__Username = 'nome-do-administrador'
$env:Admin__Users__0__PasswordHash = 'hash-gerado-no-passo-anterior'
dotnet run --project PaulaSouza.csproj
```

Para outras contas, configure `Admin__Users__1__Username` e `Admin__Users__1__PasswordHash`, e assim por diante, com hashes e senhas distintos. Para a prévia com SDK 8 substitua o nome do projeto. Acesse `/admin/login`. Variáveis de ambiente são locais à sessão e devem ser fornecidas novamente ao iniciar. Em produção, utilize um gerenciador de segredos, HTTPS e armazenamento persistente; configure chaves de proteção de dados persistentes e compartilhadas quando apropriado. Não exponha o servidor de desenvolvimento na internet.

A primeira versão não inclui gestão de contas pela interface, recuperação de senha, exclusão/reordenação de fotos, histórico de alterações, controle de acesso por usuário ou armazenamento distribuído. O limite de login é por processo. A publicação na internet depende de revisão de segurança, proteção contra tentativas distribuídas, backups e configuração de infraestrutura antes de uso real. Os atalhos de bairros e categorias consultam o catálogo local.

## Migração do catálogo público Kenlo
Em 03/12/2026 foram conferidas 44 páginas da listagem pública em duas leituras; foram identificados 527 códigos distintos. O processo preservou os seis registros já existentes e adicionou 521 registros, sem substituir dados previamente cadastrados. O backup anterior à importação está em `Data/properties.json.antes-da-importacao-1796320519173.bak`.

A importação é uma cópia pontual, não uma sincronização. Dados que não aparecem publicamente, disponibilidade atual, alterações posteriores e fotos adicionais exigem conferência. As 6.176 fotos presentes no catálogo foram copiadas para wwwroot/uploads/migracao-kenlo e seus endereços foram substituídos por caminhos locais. A verificação scripts/verificar-catalogo-local.cjs confere os arquivos e os caminhos do catálogo. Os seis registros anteriores conservaram seus dados; suas fotos também foram copiadas localmente. Os atalhos de categoria e localidade agora buscam no catálogo local. Os arquivos de leitura ficam em `Data/kenlo-importacao` e `Data/kenlo-importacao-conferencia` para conferência; os scripts em `scripts` podem auxiliar uma nova análise, mas não atualizam registros já existentes automaticamente.

Para migrar ou hospedar o sistema, mantenha Data/properties.json e todo o conteúdo de wwwroot/uploads em armazenamento persistente e inclua ambos nos backups. O JSON e os arquivos não sincronizam automaticamente com a Kenlo. Os links de encomenda e financiamento direcionam ao WhatsApp; a política de privacidade do site legado foi removida e deve ser substituída por uma política própria antes da publicação.

Para localizar e manter os arquivos do projeto, consulte docs/GUIA-DO-PROJETO.md.

## Recursos administrativos adicionados
- O menu **Alto padrão** consulta `/imoveis?min=500001` e exibe somente imóveis acima de R$ 500.000.
- Proprietário, telefone, e-mail e endereço exato são campos administrativos; somente bairro e cidade aparecem no anúncio público.
- Visualizações e visitantes únicos são registrados no detalhe do imóvel. Agendamentos ficam em `Data/appointments.json` e abrem um aviso preenchido para o WhatsApp da imobiliária.
- O relatório mensal usa SMTP configurado por variáveis `Smtp__Host`, `Smtp__Port`, `Smtp__From`, `Smtp__Username`, `Smtp__Password` e `Smtp__EnableSsl`. Sem SMTP configurado, nenhum e-mail é enviado.
- O domínio público esperado é `www.imobiliariabauru.com.br`; a publicação depende de DNS, HTTPS e proxy/hospedagem apontando para a porta interna da aplicação.

Para requisitos e testes de hospedagem, consulte docs/SEGURANCA-E-HOSPEDAGEM.md.

Para a estratégia de produção com MySQL, o esquema versionado, backup e etapas de migração, consulte docs/PRODUCAO-MYSQL.md e a pasta Database.

O SDK .NET 10 usado na verificação também está instalado localmente em `.tools/dotnet10` (aproximadamente 775 MiB). Para compilar o projeto principal neste computador sem alterar o PATH, execute `& '.\.tools\dotnet10\dotnet.exe' build PaulaSouza.csproj`. A pasta `.tools` é ignorada pelo repositório e excluída dos itens do projeto.

## Estado arquitetural atual

As referencias historicas a JSON local, MySQL e .NET 8 nao definem o runtime
atual. O projeto principal e o projeto preview usam net10.0; o runtime
operacional usa PostgreSQL/Npgsql. Consulte docs/database.md e Database/Migrations.
