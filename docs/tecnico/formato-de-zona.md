# Formato de zona (`.tmj` do Tiled)

Data: 2026-12-01

Status: formato da tarefa 1.1; aplica a decisão 8 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decidida**: o Tiled é a fonte de cada zona e um leitor próprio na biblioteca compartilhada é usado pelo servidor e pelo cliente.

O leitor é o `TmjZoneReader` (`src/Valdren.Shared/World/TmjZoneReader.cs`). Ele transforma um `.tmj` num `ZoneMap` com a grade (`ZoneGrid`), as saídas (`ZoneExit`) e os pontos (`ZonePoint`). Qualquer mapa fora deste formato é recusado com `ZoneFormatException`, cuja mensagem cita o arquivo e o que está errado. Os exemplos usados nos testes ficam em `tests/Valdren.Tests/Zones/` (`valida.tmj`, `camada-faltando.tmj`, `saida-sem-destino.tmj`, `comprimido.tmj`), e os testes em `tests/Valdren.Tests/TmjZoneReaderTests.cs`.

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
| `chao` | camada de tiles (`tilelayer`) | piso da zona | nada; o leitor só confere formato e tamanho (o cliente desenha) |
| `decoracao` | camada de tiles (`tilelayer`) | enfeites por cima do chão | nada; o leitor só confere formato e tamanho (o cliente desenha) |
| `colisao` | camada de tiles (`tilelayer`) | tiles que bloqueiam a passagem | a grade: tile diferente de zero bloqueia, zero é livre |
| `saidas` | camada de objetos (`objectgroup`) | retângulos que levam a outra zona | a lista de saídas |
| `pontos` | camada de objetos (`objectgroup`) | entrada, renascimento, monstros e NPCs | a lista de pontos |

As camadas de tiles precisam ter `width` e `height` iguais aos do mapa e `width × height` valores em `data`. Os valores são GIDs do Tiled, que podem passar de 2³¹ por causa dos bits de espelhamento; o leitor os lê como inteiros sem sinal.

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

## Unidades

- No arquivo, posições e tamanhos de objetos estão em **pixels**; no resultado, em **tiles**.
- Conversão por 32: saídas dividem `x`, `y`, `width` e `height` por 32 (são múltiplos exatos); pontos usam `floor(x / 32)` e `floor(y / 32)`, ou seja, o tile em que o ponto cai.
- Origem no **canto superior esquerdo** do mapa: x cresce para a direita, y para baixo. É a mesma convenção do `ZoneGrid`.

## O que fica fora

- Grupos de camadas (as camadas dentro de um grupo não são lidas).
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
