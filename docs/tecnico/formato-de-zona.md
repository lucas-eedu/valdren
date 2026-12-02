# Formato de zona (`.tmj` do Tiled)

Data: 2026-12-01

Status: formato da tarefa 1.1; aplica a decisão 8 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decidida**: o Tiled é a fonte de cada zona e um leitor próprio na biblioteca compartilhada é usado pelo servidor e pelo cliente.

O leitor é o `TmjZoneReader` (`src/Valdren.Shared/World/TmjZoneReader.cs`). Ele transforma um `.tmj` num `ZoneMap` com a grade (`ZoneGrid`), as saídas (`ZoneExit`), os pontos (`ZonePoint`), as camadas desenháveis (`ZoneTileLayer`) e as referências de tileset (`ZoneTilesetRef`). Qualquer mapa fora deste formato é recusado com `ZoneFormatException`, cuja mensagem cita o arquivo e o que está errado. Os exemplos usados nos testes ficam em `tests/Valdren.Tests/Zones/` (`valida.tmj`, `camada-faltando.tmj`, `saida-sem-destino.tmj`, `comprimido.tmj`), e os testes em `tests/Valdren.Tests/TmjZoneReaderTests.cs`.

## O que o leitor aceita no mapa

| Campo do mapa | Valor aceito |
| --- | --- |
| `orientation` | `orthogonal` |
| `infinite` | `false` (mapa finito) |
| `tilewidth`, `tileheight` | `32` |
| `width`, `height` | inteiros maiores que zero |

O leitor não fixa o tamanho da zona, mas as zonas do jogo têm 160×160 tiles (decidido em `docs/proximos-passos.md`); os mapas de teste são menores.

As camadas de tiles precisam ser salvas em **CSV, sem compressão**: no `.tmj` isso aparece como `data` em lista de números. Camada em `base64` ou com `compression` (`zlib`, `gzip`, `zstd`) é recusada com a mensagem "compressão/codificação não aceita; salve a camada como CSV no Tiled".

Como configurar no Tiled:

- Ao criar o mapa (Arquivo > Novo > Novo mapa): orientação **Ortogonal**, formato da camada de tiles **CSV**, ordem de desenho qualquer, tamanho do tile **32×32**, tamanho do mapa **fixo** (não marcar "Infinito").
- Num mapa já existente: Mapa > Propriedades do mapa, campo **Formato da camada de tiles** = **CSV**; e conferir que "Infinito" está desmarcado.
- Salvar como **JSON** (`.tmj`).

## Camadas

As cinco camadas são procuradas pelo nome exato, **só no nível de cima** da lista de camadas (camada dentro de grupo não conta). Nome repetido é erro. Camadas com outros nomes são ignoradas, então dá para ter camadas de apoio no editor.

| Nome | Tipo no Tiled | Para que serve | O que o servidor usa |
| --- | --- | --- | --- |
| `chao` | camada de tiles (`tilelayer`) | piso da zona | nada; o leitor devolve os GIDs em `ZoneMap.Ground` e o cliente desenha |
| `decoracao` | camada de tiles (`tilelayer`) | enfeites por cima do chão | nada; o leitor devolve os GIDs em `ZoneMap.Decoration` e o cliente desenha |
| `colisao` | camada de tiles (`tilelayer`) | tiles que bloqueiam a passagem | a grade: tile diferente de zero bloqueia, zero é livre |
| `saidas` | camada de objetos (`objectgroup`) | retângulos que levam a outra zona | a lista de saídas |
| `pontos` | camada de objetos (`objectgroup`) | entrada, renascimento, monstros e NPCs | a lista de pontos |

As camadas de tiles precisam ter `width` e `height` iguais aos do mapa e `width × height` valores em `data`. Os valores são GIDs do Tiled, que podem passar de 2³¹ por causa dos bits de espelhamento; o leitor os lê como inteiros sem sinal.

## Tilesets (lista `tilesets`)

A lista `tilesets` do mapa é opcional (mapa sem ela, ou com `"tilesets": []`, é aceito; os mapas de teste são assim). Cada item precisa de:

| Campo | Valor aceito |
| --- | --- |
| `firstgid` | inteiro maior que zero, sem repetir entre os itens |
| `source` | texto não vazio: caminho do tileset **externo** `.tsj`, relativo à pasta do mapa (por exemplo `../tilesets/provisorio.tsj`) |

Tileset **embutido** no mapa (item sem `source`) é recusado com a mensagem "use um tileset externo .tsj". No Tiled: no painel de tilesets, botão "Exportar tileset", formato JSON; depois o mapa passa a apontar para o arquivo.

O caminho do `source` (e o `image` dentro do `.tsj`) é resolvido a partir da pasta do arquivo que o cita e precisa ficar dentro de `data/` (`ZoneAssets.ResolveRelativePath`): `../tilesets/provisorio.tsj` a partir de `data/zones/` dá `data/tilesets/provisorio.tsj`. Caminho absoluto, com `\` ou `:`, com parte vazia ou que sai de `data/` é recusado.

### GID, tileset e espelhamento

- GID 0 é célula vazia.
- Antes de achar o tileset, saem os 4 bits altos do GID (espelhamento horizontal, vertical, diagonal e rotação hexagonal; máscara `0x0FFFFFFF`). Célula com só esses bits também é vazia.
- O tileset do GID é o de **maior `firstgid` menor ou igual** ao GID; o id local é `GID − firstgid`. GID sem tileset (abaixo de todos os `firstgid`, ou mapa sem tilesets) é erro que cita o mapa.
- **Espelhamento e rotação não são desenhados** nesta versão: o cliente desenha o tile sem espelhar. Não use "Virar" nem "Girar" no Tiled até o cliente desenhar isso.

### Formato aceito do `.tsj`

Lido pelo `TsjTilesetReader` (`src/Valdren.Shared/World/TsjTilesetReader.cs`); fora disto, recusa com `ZoneFormatException` que cita o arquivo `.tsj`.

| Campo | Valor aceito |
| --- | --- |
| `type` | `tileset`, quando presente |
| `tilewidth`, `tileheight` | `32` |
| `image` | texto não vazio: uma imagem em grade (tileset de coleção de imagens é recusado) |
| `imagewidth`, `imageheight` | inteiros maiores que zero |
| `columns`, `tilecount` | inteiros maiores que zero (obrigatórios) |
| `margin`, `spacing` | inteiros maiores ou iguais a zero; ausentes valem 0 |

Os tiles, nas colunas e fileiras declaradas, com margem e espaçamento, precisam caber na imagem. O id local `n` fica na coluna `n % columns` e na fileira `n / columns` do atlas. Outros campos (`name`, `properties`, `tiles`) são ignorados.

## Saídas (camada `saidas`)

Cada objeto precisa ser um **retângulo** simples: sem `point`, `ellipse`, `polygon`, `polyline`, `text` nem `gid`, e com rotação 0. `x`, `y`, `width` e `height` precisam ser múltiplos de 32 px, com largura e altura maiores que zero, e o retângulo inteiro dentro do mapa (use "Encaixar na grade" no Tiled).

| Propriedade | Tipo no Tiled | Obrigatória | Unidade |
| --- | --- | --- | --- |
| `destino_zona` | `string` | sim (texto não vazio) | nome da zona de destino |
| `destino_x` | `int` | sim (≥ 0) | coluna do tile de destino |
| `destino_y` | `int` | sim (≥ 0) | fileira do tile de destino |

## Pontos (camada `pontos`)

Cada objeto precisa ser um **ponto** (`"point": true`; ferramenta "Inserir ponto" no Tiled) dentro do mapa.

| Propriedade | Tipo no Tiled | Obrigatória | Valores |
| --- | --- | --- | --- |
| `tipo` | `string` | sim | `entrada`, `renascimento`, `monstro`, `npc` |
| `id` | `string` | sim para `monstro` e `npc`; opcional para `entrada` e `renascimento` | identificador do conteúdo (monstro ou NPC) |

Quando `id` falta (ou está vazio) em `entrada` ou `renascimento`, o resultado traz `null`.

## Zonas do jogo

- As zonas do jogo ficam em `data/zones/<nome>.tmj`. O valor de `destino_zona` é o nome do arquivo sem extensão (por exemplo, `pastos-do-moinho` aponta para `data/zones/pastos-do-moinho.tmj`).
- A propriedade opcional `reservada` (`bool`) numa saída marca que a zona de destino ainda não existe (por exemplo, a saída dos Pastos do Moinho para `vau-do-tharn`). O leitor a ignora; a validação do destino continua para a tarefa 1.3.
- O tileset provisório, de cor sólida, fica em `data/tilesets/` (`provisorio.png` e `provisorio.tsj`). Mapas e tileset levam a propriedade `provisorio` (`bool`, `true`).
- Os rascunhos da Vila de Tharn e dos Pastos do Moinho, e o tileset provisório, são gerados por `tools/gerar-zonas-rascunho.cs` (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Os arquivos gerados ficam versionados e continuam editáveis no Tiled; rodar o script de novo sobrescreve as edições. Os testes em `tests/Valdren.Tests/TharnDraftZonesTests.cs` conferem as duas zonas.

## Como o servidor e o cliente usam a zona

- **Id da zona**: o nome do arquivo sem extensão (`vila-de-tharn`), a mesma convenção de `destino_zona`. Só é aceito `^[a-z0-9-]+$` (`ZoneAssets.IsValidZoneId`); o recurso da zona é `data/zones/<id>.tmj`.
- **Servidor**: sobe na zona inicial `vila-de-tharn`, **provisória** e fixa em `src/Valdren.Server/Program.cs` até a persistência do personagem (marco 2). Lê `data/zones/vila-de-tharn.tmj` ao lado do executável (o `Valdren.Server.csproj` copia os `.tmj` de `data/zones/` para a saída), usa a camada `colisao` como grade e o primeiro ponto `entrada` como entrada. Mapa ausente, inválido, sem ponto `entrada` ou com a entrada bloqueada encerra o servidor com mensagem em português e código de saída 3.
- **Protocolo**: o `ServerWelcome` leva o id textual da zona (`ZoneId`); versão 2 do protocolo.
- **Cliente**: os `.tmj` de `data/zones/` e os `.tsj` e `.png` de `data/tilesets/` entram no assembly do cliente como **recursos embutidos** (`EmbeddedResource` em `client/Valdren.Client.csproj`, nome lógico igual ao caminho relativo, por exemplo `data/zones/vila-de-tharn.tmj`). Assim funcionam no editor e no export, sem cópia manual e sem duplicar arquivos em `client/`. Ao receber o `ServerWelcome`, o `ZoneView` confere o id, lê o mapa e os tilesets com os mesmos leitores do servidor, monta um `TileSet` em tempo de execução (um `TileSetAtlasSource` por tileset, tile 32×32, PNG carregado com `Image.LoadPngFromBuffer`) e desenha `chao` e `decoracao` em dois `TileMapLayer` (chão embaixo), com filtro de textura nearest. Id inválido, recurso ausente ou arquivo fora do formato volta à tela inicial com o aviso "Não foi possível carregar a zona." e registra o detalhe no log.
- A troca de zona pelas saídas fica para a tarefa 1.3.

## Unidades

- No arquivo, posições e tamanhos de objetos estão em **pixels**; no resultado, em **tiles**.
- Conversão por 32: saídas dividem `x`, `y`, `width` e `height` por 32 (são múltiplos exatos); pontos usam `floor(x / 32)` e `floor(y / 32)`, ou seja, o tile em que o ponto cai.
- Origem no **canto superior esquerdo** do mapa: x cresce para a direita, y para baixo. É a mesma convenção do `ZoneGrid`.

## O que fica fora

- Grupos de camadas (as camadas dentro de um grupo não são lidas).
- Tilesets embutidos no mapa e tilesets de coleção de imagens.
- Desenho de tiles espelhados ou girados (os bits são ignorados).
- Mapas infinitos.
- Camadas em base64 ou com compressão.
- Orientações diferentes de ortogonal (isométrica, hexagonal, escalonada) e tiles diferentes de 32×32.
- Validação do destino das saídas (se a zona existe e se o tile está dentro dela): fica para a tarefa 1.3.
- Validação dos `id` de monstros e NPCs contra `data/`: fica para as tarefas 3.1 e 6.1.

## Exemplo mínimo

Mapa 2×2 com um tile de colisão, uma saída e um ponto de entrada (campos que o leitor ignora foram omitidos):

```json
{
  "orientation": "orthogonal",
  "infinite": false,
  "tilewidth": 32,
  "tileheight": 32,
  "width": 2,
  "height": 2,
  "layers": [
    { "name": "chao", "type": "tilelayer", "width": 2, "height": 2, "data": [1, 1, 1, 1] },
    { "name": "decoracao", "type": "tilelayer", "width": 2, "height": 2, "data": [0, 0, 0, 0] },
    { "name": "colisao", "type": "tilelayer", "width": 2, "height": 2, "data": [0, 1, 0, 0] },
    {
      "name": "saidas", "type": "objectgroup",
      "objects": [
        {
          "id": 1, "name": "saida", "x": 0, "y": 32, "width": 32, "height": 32, "rotation": 0,
          "properties": [
            { "name": "destino_zona", "type": "string", "value": "teste_a" },
            { "name": "destino_x", "type": "int", "value": 1 },
            { "name": "destino_y", "type": "int", "value": 2 }
          ]
        }
      ]
    },
    {
      "name": "pontos", "type": "objectgroup",
      "objects": [
        {
          "id": 2, "name": "entrada", "point": true, "x": 16, "y": 16,
          "properties": [ { "name": "tipo", "type": "string", "value": "entrada" } ]
        }
      ]
    }
  ]
}
```

Resultado: grade 2×2 com o tile (1, 0) bloqueado; uma saída no tile (0, 1), de 1×1, para o tile (1, 2) da zona `teste_a`; um ponto de entrada no tile (0, 0). O `valida.tmj` dos testes tem um exemplo completo, como o Tiled salva.
