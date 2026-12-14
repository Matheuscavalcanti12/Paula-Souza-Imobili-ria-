# Armazenamento de fotografias - Etapa 3

## Evidências atuais

- O vínculo oficial previsto no schema é property_photos(property_id, storage_key, sort_order).
- O repositório PostgreSQL já consulta property_photos para montar Property.Photos.
- O fluxo administrativo ainda grava arquivos fisicamente e gera nomes aleatórios controlados pelo servidor.
- A validação estrutural atual aceita somente JPEG e PNG, verifica assinatura e limita dimensões a 24 megapixels.
- O ambiente local analisado possui wwwroot/uploads e runtime-data/uploads; nenhum arquivo foi movido, excluído ou substituído.
- O catálogo JSON local esperado não está presente neste checkout; portanto, não foi possível inferir vínculos por aproximação.

## Manifesto

scripts/build-photo-manifest.ps1 produz manifesto sem modificar fotografias:

- identificação do imóvel quando existir catálogo local;
- referência original;
- caminho físico;
- tamanho;
- SHA-256;
- ordenação;
- indicação de arquivo físico sem referência local.

O manifesto não altera property_photos, metadata_json nem arquivos físicos.

## Divergências que exigem revisão manual

Não é permitido associar uma fotografia por nome parecido, posição, análise visual ou suposição. A comparação oficial deverá usar:

1. exportação somente leitura de properties;
2. exportação somente leitura de property_photos;
3. manifesto físico;
4. conferência do storage_key exato e do checksum.

Arquivos sem vínculo, vínculos sem objeto físico e divergências de checksum devem ser encaminhados para revisão. Nenhum deles deve ser excluído automaticamente.

## Object Storage S3

A integração S3 e CDN ainda não foi ativada. O projeto não possui SDK S3 nem biblioteca de processamento de imagens disponível localmente. Para implementação posterior será necessário aprovar dependências e definir:

- endpoint compatível com S3;
- bucket e prefixos separados por ambiente;
- credencial somente para o worker de upload;
- criptografia no servidor;
- política privada por padrão;
- URL pública/CDN somente para objetos publicados;
- lifecycle para versões temporárias e órfãos;
- limites de tamanho e conteúdo;
- antivírus ou pipeline de quarentena;
- geração de thumbnails fora da requisição web.

Até essa definição, o armazenamento local existente permanece preservado e não deve ser migrado automaticamente.

## Critério de segurança

O layout, os componentes, as URLs funcionais e os vínculos existentes não devem ser alterados durante a produção do manifesto.
