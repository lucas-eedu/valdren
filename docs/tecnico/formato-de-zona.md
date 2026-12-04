# Formato de zona (`.tmj` do Tiled)

Data: 2026-12-01

Status: formato da tarefa 1.1; aplica a decisão 8 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decidida**: o Tiled é a fonte de cada zona e um leitor próprio na biblioteca compartilhada é usado pelo servidor e pelo cliente.

O leitor é o `TmjZoneReader` (`src/Valdren.Shared/World/TmjZoneReader.cs`). Ele transforma um `.tmj` num `ZoneMap` com a grade da camada `colisao` (`ZoneGrid`), as saídas (`ZoneExit`), os pontos (`ZonePoint`), as camadas desenháveis (`ZoneTileLayer`: `chao` e `decoracao`, mais as opcionais `chao_2`, `objetos` e `acima`) e as referências de tileset (`ZoneTilesetRef`). Ele continua puro e não lê os `.tsj`: quem junta mapa e tilesets é o `ZoneTilesetLoader`, e a colisão pela propriedade `colide` dos tiles é somada à grade depois, pelo `ZoneCollision` (ver "Colisão"). Qualquer mapa fora deste formato é recusado com `ZoneFormatException`, cuja mensagem cita o arquivo e o que está errado. Os exemplos usados nos testes ficam em `tests/Valdren.Tests/Zones/` (`valida.tmj`, `camada-faltando.tmj`, `saida-sem-destino.tmj`, `comprimido.tmj`, `v2-camadas.tmj`), e os testes em `tests/Valdren.Tests/TmjZoneReaderTests.cs`.

## O que o leitor aceita no mapa

| Campo do mapa | Valor aceito |
| --- | --- |
| `orientation` | `orthogonal` |
| `infinite` | `false` (mapa finito) |
| `tilewidth`, `tileheight` | `32` |
| `width`, `height` | inteiros maiores que zero |

### Propriedades do mapa (lista `properties`)

A lista `properties` do mapa é opcional. Propriedades desconhecidas (como `provisorio`) são ignoradas; cada item precisa ter `name`.

| Propriedade | Tipo no Tiled | Obrigatória | Para que serve |
| --- | --- | --- | --- |
| `segura` | `bool` | não; ausente é `false` | zona segura, **sem combate**: escolher alvo vale, mas nenhum ataque acontece (`ZoneMap.IsSafe`, `Zone.IsSafe`) |
| `luz_ambiente` | `color` | não; ausente ou vazia é luz de dia | cor que multiplica o mundo no cliente (iluminação da zona, issue #143); o servidor não a usa (`ZoneMap.AmbientLight`) |
| `bonus_grupo_xp` | `int` | não; ausente é 0 | bônus de grupo da zona na experiência, em pontos percentuais somados ao bônus por membro, só com 2 ou mais elegíveis no abate (`ZoneMap.PartyBonus.ExperiencePercent`, `Zone.PartyBonus`; #239, ver `docs/tecnico/grupo.md`) |
| `bonus_grupo_loot` | `int` | não; ausente é 0 | bônus de grupo da zona na chance de cada `drops` do monstro, em porcentagem, só com 2 ou mais elegíveis (`ZoneMap.PartyBonus.LootPercent`; #239) |
| `ajustada_a_mao` | `bool` | não | ignorada pelo leitor; marca a zona como ajustada à mão no Tiled: o gerador de zonas v2 se recusa a sobrescrevê-la (issue #144) |
| `gerador` | `string` | não | ignorada pelo leitor; gravada pelo gerador de zonas v2 com o valor `v2` |
| `semente` | `int` | não | ignorada pelo leitor; semente usada pelo gerador de zonas v2 |

`segura` com tipo diferente de `bool` (inclusive sem tipo) ou com valor que não seja `true`/`false` é recusada com `ZoneFormatException` que cita o arquivo. No Tiled: Mapa > Propriedades do mapa, adicionar propriedade do tipo **bool** com o nome `segura`. Das zonas atuais, só a Vila de Tharn é segura (**decidido** em `docs/design/2026-12-01-regiao-campos-de-tharn.md`).

`bonus_grupo_xp` e `bonus_grupo_loot` (**decidido por delegação, a revisar**, #239) precisam ser do tipo `int`, com valor inteiro de 0 a 500 (limite contra erro de digitação); outro tipo (inclusive sem tipo) ou valor fora da faixa é recusado com `ZoneFormatException` que cita o arquivo e a propriedade. O gerador v2 as grava a partir do campo `bonusGrupo` da configuração. Hoje só a Guarnição Caída as tem (30 e 50, **provisórios**, `docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md`).

`luz_ambiente` precisa ser do tipo `color` (no Tiled: Mapa > Propriedades do mapa, adicionar propriedade do tipo **color**). O Tiled grava a cor como `#AARRGGBB`; o leitor aceita também `#RRGGBB`, em hexadecimal, e **ignora o alfa** (a intensidade fica na energia das luzes). Valor vazio (`""`, cor "não definida" no Tiled) vale como ausente: `ZoneMap.AmbientLight` é `null` e o cliente não escurece nada. Tipo diferente de `color` (inclusive sem tipo) ou valor fora dos dois formatos é recusado com `ZoneFormatException` que cita o arquivo e a propriedade. O nome é **proposta** (valor provisório, `docs/design/2026-12-03-valores-provisorios-iluminacao.md`). Das zonas de `data/zones/`, têm `luz_ambiente` as Granjas Queimadas (cinzenta, desde a #150), a Orla da Mata (escura, desde a #151) e a Guarnição Caída (cinzenta, desde a #239); as outras ficam com a luz de dia.

O leitor não fixa o tamanho da zona, mas as zonas do jogo passam a ter 96×96 tiles (decidido em 2026-12-02, `docs/proximos-passos.md`; a Vila de Tharn já tem 96×96, gerada pelo gerador v2 desde a #146, o Vau do Tharn também, desde a #148, as Colinas do Vigia, desde a #149, a Orla da Mata, desde a #151, os Pastos do Moinho, desde a #147, e as Granjas Queimadas, desde a #150: todas as zonas atuais têm 96×96); os mapas de teste são menores.

As camadas de tiles precisam ser salvas em **CSV, sem compressão**: no `.tmj` isso aparece como `data` em lista de números. Camada em `base64` ou com `compression` (`zlib`, `gzip`, `zstd`) é recusada com a mensagem "compressão/codificação não aceita; salve a camada como CSV no Tiled".

Como configurar no Tiled:

- Ao criar o mapa (Arquivo > Novo > Novo mapa): orientação **Ortogonal**, formato da camada de tiles **CSV**, ordem de desenho qualquer, tamanho do tile **32×32**, tamanho do mapa **fixo** (não marcar "Infinito").
- Num mapa já existente: Mapa > Propriedades do mapa, campo **Formato da camada de tiles** = **CSV**; e conferir que "Infinito" está desmarcado.
- Salvar como **JSON** (`.tmj`).

## Camadas

As oito camadas são procuradas pelo nome exato, **só no nível de cima** da lista de camadas (camada dentro de grupo não conta). As cinco antigas são obrigatórias; `chao_2`, `objetos` e `acima` (issue #141) são opcionais. Nome repetido é erro, inclusive nas opcionais. Camadas com outros nomes são ignoradas, então dá para ter camadas de apoio no editor.

| Nome | Tipo no Tiled | Obrigatória | Para que serve | O que o servidor usa |
| --- | --- | --- | --- | --- |
| `chao` | camada de tiles (`tilelayer`) | sim | piso da zona | só os tiles com `colide` (ver "Colisão"); o leitor devolve os GIDs em `ZoneMap.Ground` e o cliente desenha |
| `chao_2` | camada de tiles (`tilelayer`) | não | **proposta** do especialista: segundo chão, para as transições do terreno (bordas de terra, água, areia) por cima do `chao` | só os tiles com `colide`; GIDs em `ZoneMap.Ground2` (`null` se a camada falta) |
| `decoracao` | camada de tiles (`tilelayer`) | sim | enfeites por cima do chão | só os tiles com `colide`; GIDs em `ZoneMap.Decoration`; o cliente desenha |
| `objetos` | camada de tiles (`tilelayer`) | não | **proposta** do especialista: objetos altos (árvores, casas, muros), desenhados com ordenação por profundidade junto dos personagens | só os tiles com `colide`; GIDs em `ZoneMap.Objects` (`null` se a camada falta) |
| `acima` | camada de tiles (`tilelayer`) | não | **proposta** do especialista: o que fica sempre por cima dos personagens (copas, telhados, toldos) | só os tiles com `colide`; GIDs em `ZoneMap.Above` (`null` se a camada falta) |
| `colisao` | camada de tiles (`tilelayer`) | sim | tiles que bloqueiam a passagem | a grade: tile diferente de zero bloqueia, zero é livre |
| `saidas` | camada de objetos (`objectgroup`) | sim | retângulos que levam a outra zona | a lista de saídas |
| `pontos` | camada de objetos (`objectgroup`) | sim | entrada, renascimento, monstros e NPCs | a lista de pontos |

Os nomes `chao_2`, `objetos` e `acima` são **proposta** (valor provisório): seguem o padrão das outras camadas, em português minúsculo e sem acento, e trocar depois é só renomear a constante no `TmjZoneReader` e a camada no Tiled.

**Ordem de desenho**: segue o nome da camada, não a posição dela no arquivo: `chao`, `chao_2`, `decoracao`, `objetos` (ordenada por profundidade com os personagens) e `acima` (`ZoneMap.DrawLayers`). O cliente desenha todas as camadas presentes: `chao`, `chao_2` e `decoracao` por baixo de tudo; `objetos` ordenada por Y junto com os bonecos; `acima` por cima dos bonecos, semitransparente em volta do próprio jogador quando ele está embaixo dela (detalhes no item **Cliente** abaixo). Mapa sem as camadas novas é lido e desenhado exatamente como antes.

**Montando o mapa no Tiled**: a base que colide de um objeto alto (tronco da árvore, parede de baixo da casa, pé do muro) vai em `objetos`, com o tile marcado `colide` no tileset; o boneco que passa atrás dela fica escondido e o que passa na frente aparece. O que o jogador atravessa por baixo (copa, telhado, toldo, arco) vai em `acima`, **sem** `colide`; o cliente deixa essa camada semitransparente em volta do jogador quando ele está no tile ou logo abaixo de um tile dela.

As camadas de tiles, obrigatórias ou opcionais, precisam ser `tilelayer`, ter `width` e `height` iguais aos do mapa e `width × height` valores em `data`, em CSV. Os valores são GIDs do Tiled, que podem passar de 2³¹ por causa dos bits de espelhamento; o leitor os lê como inteiros sem sinal.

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
| `tiles` | lista opcional (ausente ou `null` vale vazia); ver abaixo |

Os tiles, nas colunas e fileiras declaradas, com margem e espaçamento, precisam caber na imagem. O id local `n` fica na coluna `n % columns` e na fileira `n / columns` do atlas. Outros campos (`name`, `properties` do tileset, `wangsets`) são ignorados.

#### Lista `tiles`: propriedades `colide`, `luz` e `luz_raio` e animação

Cada item da lista `tiles` descreve um tile do tileset:

| Campo do item | Valor aceito |
| --- | --- |
| `id` | inteiro de 0 a `tilecount − 1`, sem repetir entre os itens |
| `properties` | lista opcional; só as propriedades `colide`, `luz` e `luz_raio` são lidas, as outras (como `nome` e `nota`) são ignoradas |
| `animation` | lista opcional e não vazia de quadros `{ "tileid": …, "duration": … }`: `tileid` de 0 a `tilecount − 1` e `duration` inteiro maior que zero, em milissegundos |

- **`colide`** (tipo `bool` no Tiled; ausente é `false`): o tile bloqueia a passagem em qualquer camada de desenho em que for usado. Tipo diferente de `bool` (inclusive sem tipo) ou valor que não seja `true`/`false` é recusado com `ZoneFormatException` que cita o arquivo e o id do tile, por exemplo "o tile de id 2 tem a propriedade 'colide' do tipo \"string\", mas o esperado é 'bool'.". No Tiled: no editor do tileset, selecionar o tile e adicionar propriedade do tipo **bool** com o nome `colide`. Os ids ficam em `ZoneTileset.CollidingTiles` (`ZoneTileset.Collides(id)`).
- **`animation`**: os quadros ficam em `ZoneTileset.Animations`, por id do tile animado, na ordem do arquivo (`ZoneTileFrame(LocalId, DurationMs)`). Lista vazia, `tileid` fora do tileset ou `duration` menor ou igual a zero é recusado citando o arquivo e o tile. O servidor não usa as animações. O cliente as anima por tiras (`ZoneTileAnimations`): cada tile animado ganha uma fonte de atlas própria com os quadros lado a lado e as durações do Tiled, e os tiles usados como quadro continuam podendo ser postos sozinhos no mapa.
- **`luz`** (tipo `color`) e **`luz_raio`** (tipo `int`, ≥ 1, opcional; ausente é 4 tiles, **provisório**): o tile é uma fonte de luz, com essa cor (mesmos formatos e alfa ignorado de `luz_ambiente`) e esse raio em tiles. Cada célula com o tile, em qualquer camada de desenho, vira uma luz no centro dela (`ZoneLights.Collect`; tile espelhado também conta). `luz` vazia vale como ausente; `luz_raio` sem `luz` é ignorada. Tipo ou valor errado é recusado citando o arquivo e o id do tile, por exemplo "o tile de id 3 tem a propriedade 'luz_raio' igual a 0, mas o esperado é um inteiro maior ou igual a 1.". Ficam em `ZoneTileset.LightTiles`, comparadas na igualdade do `ZoneTileset`. O servidor não as usa. No Tiled: no editor do tileset, selecionar o tile e adicionar as propriedades do tipo **color** e **int**.

Os sete `.tsj` de `data/tilesets/` (`provisorio.tsj`, `lpc-terreno.tsj`, `lpc-construcoes.tsj`, `lpc-objetos-diversos.tsj` e, da vila de madeira, de 16 colunas, `lpc-vila-cercas.tsj`, `lpc-vila-decoracoes.tsj` e `lpc-casas.tsj`) são aceitos; os três LPC de 32 colunas têm tiles com `colide`: no `lpc-terreno.tsj`, os blocos de água, buraco e lava e as bases dos objetos (árvores, moita, toco); no `lpc-construcoes.tsj` e no `lpc-objetos-diversos.tsj`, as bases dos objetos do catálogo `lpc-objetos.json` que estão na grade de 32 px (issue #145; lista em `docs/arte/objetos-do-mundo.md`). No `lpc-construcoes.tsj`, o tile da chama da `tocha` (id 733, coluna 29 e fileira 22 do atlas; a haste fica no tile de baixo, id 765) tem `luz` `#FFB45A` e `luz_raio` 3, **provisórios**. No `lpc-vila-decoracoes.tsj`, o tile da fogueira (id 776, coluna 8 e fileira 48 do atlas; a ponta da chama fica no tile de cima, id 760) tem `luz` `#FFB45A` e `luz_raio` 3, também **provisórios** (issue #148, valores em `docs/design/2026-12-03-valores-provisorios-vau-do-tharn-v2.md`).

## Colisão

A grade de uma zona soma duas fontes (`ZoneCollision.Apply`, na biblioteca compartilhada, usado pelo servidor e pelo cliente):

1. a camada `colisao`: tile diferente de zero bloqueia;
2. as camadas de desenho presentes (`chao`, `chao_2`, `decoracao`, `objetos`, `acima`): o tile fica bloqueado se, em qualquer uma delas, o GID cair num tile com `colide` igual a `true`, em qualquer tileset do mapa.

Os bits de espelhamento do GID são ignorados (`ZoneAssets.SplitGid`), então um tile `colide` virado também bloqueia. GID sem tileset e id local fora do `tilecount` do tileset são recusados com `ZoneFormatException` que cita o mapa, a camada e o tile. Mapa sem nenhum tile `colide` (como as zonas atuais, que usam só o `provisorio.tsj`) fica com a grade igual à da camada `colisao`.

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
| `tipo` | `string` | sim | `entrada`, `renascimento`, `monstro`, `npc`, `local`, `coleta`, `luz` |
| `id` | `string` | sim para `monstro`, `npc`, `local` e `coleta`; opcional para `entrada` e `renascimento`; não lido em `luz` | identificador do conteúdo (monstro, NPC, lugar de missão ou item de coleta); em `local` e `coleta`, na convenção de id de `data/` |

Quando `id` falta (ou está vazio) em `entrada` ou `renascimento`, o resultado traz `null`.

### Pontos `luz` (iluminação)

O ponto `tipo = luz` (issue #143) é uma fonte de luz desenhada só pelo cliente: fogueira, braseiro, lampião. Ele **não** entra em `ZoneMap.Points` (o servidor e os testes de conteúdo não o veem) e vai para `ZoneMap.Lights` (`ZoneMap.LightPoints`, nunca nula) como `ZoneLight`, com a posição em **pixels**, como está no arquivo (sem virar tile), na ordem do arquivo. Não exige `id`.

| Propriedade | Tipo no Tiled | Obrigatória | Valores |
| --- | --- | --- | --- |
| `raio` | `int` | não; ausente é 4 (**provisório**) | raio da luz em tiles (≥ 1); o cliente desenha raio × 32 px |
| `cor` | `color` | não; ausente ou vazia é `#FFB45A`, laranja de fogo (**provisório**) | cor da luz, `#RRGGBB` ou `#AARRGGBB` (alfa ignorado) |

`raio` de outro tipo ou menor que 1, ou `cor` de outro tipo ou fora do formato, é recusado com `ZoneFormatException` que cita o arquivo e o objeto, por exemplo "o objeto 'tocha' (id 7) da camada 'pontos' tem a propriedade 'raio' igual a 0, mas o esperado é um inteiro maior ou igual a 1.". O mapa de teste `tests/Valdren.Tests/Zones/luzes.tmj` tem `luz_ambiente` e dois pontos `luz` (um com `raio` e `cor`, outro sem).

### Propriedades dos pontos `monstro`

Só os pontos `monstro` leem estas três propriedades (tarefa 3.4); nos outros tipos de ponto elas são ignoradas.

| Propriedade | Tipo no Tiled | Obrigatória | Valores |
| --- | --- | --- | --- |
| `quantidade` | `int` | não; ausente é 1 | quantos monstros o ponto mantém (≥ 1); todos do mesmo ponto formam um grupo |
| `raio` | `int` | não; ausente é 0 | raio de surgimento em tiles, distância de Chebyshev a partir do ponto (≥ 0) |
| `nivel` | `int` | não; ausente é o menor nível da faixa do monstro | nível dos monstros do ponto (≥ 1) |

Tipo diferente de `int` (inclusive sem tipo) ou valor não inteiro ou abaixo do mínimo é recusado com `ZoneFormatException` que cita o arquivo e o ponto, por exemplo "o objeto 'lobo' (id 3) da camada 'pontos' tem a propriedade 'quantidade' igual a 0, mas o esperado é um inteiro maior ou igual a 1." No Tiled: no ponto, adicionar propriedade do tipo **int** com o nome.

O leitor não conhece `data/`; a validação contra os dados é do servidor, ao montar a zona (`Zone.FromMap`). A carga falha (mensagem em português citando a zona, o tile do ponto e o id; código de saída 3) se:

- o `id` do ponto não existe em `data/monsters.json`;
- `nivel` fica fora da faixa `minLevel` a `maxLevel` do monstro;
- o monstro tem tamanho de grupo (`minGroupSize` e `maxGroupSize` em `data/monsters.json`, tarefa 8.3) e a `quantidade` do ponto fica fora dele, por exemplo "O ponto de monstro 'lobo-das-colinas' no tile (40, 12) da zona 'colinas-do-vigia' tem quantidade 2, fora do tamanho de grupo do monstro (3 a 4)." (hoje o Saqueador aceita 2 a 3 e o Lobo das colinas 3 a 4; `ZoneContentTests` confere o mesmo em toda zona de `data/zones/`);
- o tile do ponto está bloqueado ou dentro de uma saída;
- o ponto está numa zona `segura` (monstros não entram em zona segura).

Cada ponto faz surgir `quantidade` monstros, cada um num tile livre sorteado a no máximo `raio` do ponto, fora de qualquer saída (o próprio ponto conta). Monstros podem dividir o tile. O comportamento deles está em `docs/tecnico/monstros.md`.

### Pontos `npc`

O ponto `npc` só lê `id` e `tipo` (tarefa 6.1). Ao montar a zona (`Zone.FromMap`), o servidor resolve cada um contra `data/npcs.json`, e a carga falha (mensagem em português citando a zona, o tile do ponto e o id; código de saída 3) se:

- o `id` do ponto não existe em `data/npcs.json`;
- o tile do ponto está bloqueado;
- o tile do ponto está dentro de uma saída.

Cada ponto vira uma entidade `Npc` parada no tile do ponto, sem IA e sem combate, criada depois dos monstros. Zona segura aceita NPC. O diálogo está em `docs/tecnico/npcs-e-dialogos.md`.

### Pontos `local` e `coleta` (missões)

Dois tipos de ponto da tarefa 6.2 (ver `docs/tecnico/missoes.md`):

| Tipo | Propriedade | Tipo no Tiled | Obrigatória | Valores |
| --- | --- | --- | --- | --- |
| `local` | `id` | `string` | sim | id do lugar, na convenção de id de `data/` (`marco-de-teste`); é o `localId` dos objetivos `ir_ate` |
| `local` | `raio` | `int` | não; ausente é 0 | distância de chegada em tiles, Chebyshev (≥ 0): o jogador está no lugar a até `raio` do tile do ponto, na mesma zona |
| `coleta` | `id` | `string` | sim | id do item em `data/items.json`, do tipo `missao` |
| `coleta` | `reaparecimento` | `int` | sim | tempo em **segundos** para o item voltar depois de pego (≥ 1) |

O `local` ignora `reaparecimento` e a `coleta` ignora `raio`. `id` fora da convenção, `raio` abaixo de 0 e `reaparecimento` ausente, de outro tipo ou abaixo de 1 são recusados com `ZoneFormatException`, por exemplo "o objeto 'carta' (id 4) da camada 'pontos' não tem a propriedade 'reaparecimento' (inteiro maior ou igual a 1, em segundos, tipo 'int' no Tiled)." O leitor guarda o raio em `ZonePoint.Radius` e o tempo em `ZonePoint.RespawnSeconds`.

Ao subir, o servidor confere os dois contra os dados, e a carga falha (mensagem em português citando a zona, o tile e o id; código de saída 3) se:

- o item da `coleta` não existe em `data/items.json` ou não é do tipo `missao`;
- o tile da `coleta` está bloqueado ou dentro de uma saída;
- o id de um `local` se repete, na mesma zona ou entre zonas: ids de `local` são **únicos no mundo inteiro** (`WorldLoader.QuestLocalProblem`);
- o `localId` de algum objetivo `ir_ate` de `data/quests.json` não tem ponto `local` em nenhuma zona carregada.

Cada ponto `coleta` vira uma entidade `Gatherable` (tipo 3) parada no tile do ponto, sem combate, com o nome do item e nível 1, criada depois dos NPCs; o ponto `local` não cria entidade. Zona segura aceita os dois. Desde a tarefa 8.5, os Pastos do Moinho, o Vau do Tharn, as Colinas do Vigia e as Granjas Queimadas têm pontos `local` e `coleta` das missões da região (lista na seção "Zonas do jogo" e em `docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md`); a Vila de Tharn e a Orla da Mata não têm nenhum. O mapa de teste `tests/Valdren.Tests/Zones/pontos-de-missao.tmj` tem os dois.

## Zonas do jogo

- As zonas do jogo ficam em `data/zones/<nome>.tmj`. O valor de `destino_zona` é o nome do arquivo sem extensão (por exemplo, `pastos-do-moinho` aponta para `data/zones/pastos-do-moinho.tmj`).
- A propriedade opcional `reservada` (`bool`) numa saída marca que a zona de destino ainda não existe (por exemplo, a saída da Orla da Mata para `bosque-de-ysmer`). O leitor a ignora; o servidor confere o destino ao subir e deixa a saída inativa enquanto a zona não existir (ver abaixo).
- O tileset provisório, de cor sólida, fica em `data/tilesets/` (`provisorio.png` e `provisorio.tsj`), com 7 tiles (224×32): `grama`, `terra`, `agua`, `parede`, `madeira`, `agua-rasa` (GID 6, do vau) e `arvore` (GID 7, da Orla), acrescentados no fim para os outros GIDs não mudarem. Mapas e tileset levam a propriedade `provisorio` (`bool`, `true`).
- A Vila de Tharn leva a propriedade de mapa `segura` (`bool`, `true`); os Pastos do Moinho, o Vau do Tharn, as Colinas do Vigia, as Granjas Queimadas, a Orla da Mata, a Pedreira Velha e a Guarnição Caída não a têm (zonas de combate).
- Desde a #147 os Pastos do Moinho vêm do gerador v2, em 96×96, com campo aberto, manchas de terra, cercas caídas (carimbo `cerca-caida`), um riacho com ponte de madeira (`ponte-madeira-vertical`), o moinho abandonado (carimbo `moinho-abandonado`) e a carroça roubada (carimbo `carroca-roubada`) junto da estrada da Vila ao Vau (traçado em `docs/design/2026-12-03-valores-provisorios-pastos-do-moinho-v2.md`, com os mesmos ids de saídas e pontos); a Vila chega neles em (47, 91) e o Vau em (79, 4). O resto deste item descreve o rascunho anterior. A Vila de Tharn e os Pastos do Moinho seguiam a disposição da tarefa 8.1e (posições **provisórias**, `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md`). Os Pastos têm 12 pontos `monstro` com 29 monstros, níveis 1 a 3: coelhos-de-chifre ao sul, perto da vila; javalis do campo no meio; saqueadores em grupos de 2 ou 3 ao norte, perto do caminho para o Vau. Todos ficam fora dos setores vizinhos do tile de chegada da Vila (79, 155), mesmo somando o raio de vagar. A Vila de Tharn não tem nenhum. Desde a tarefa 8.5, os Pastos têm também 4 pontos `coleta` de `erva-de-cicatriz` em volta do cercado do moinho, por fora ((90, 50), (115, 50), (90, 75) e (115, 75), 45 s), e o ponto `local` `moinho-abandonado` dentro do cercado, em (102, 68), raio 3 (**provisórios**).
- A Vila de Tharn tem nove pontos `npc`, um para cada NPC de `data/npcs.json`, cada um na frente da sua construção (posto da Capitã, templo, forja, casa do Tobias, quadro de avisos e pátio dos mestres), e o renascimento fica no adro do templo, em (69, 67). Os Pastos do Moinho não têm NPC.
- O Vau do Tharn (`vau-do-tharn`, níveis 3 a 5) segue a disposição da tarefa 8.1a (posições **provisórias**, `docs/design/2026-12-02-valores-provisorios-vau-do-tharn.md`): rio largo de oeste a leste nas fileiras 70 a 89, cortado por três travessias livres (o vau raso, o tabuleiro da ponte quebrada, cujo vão bloqueia, e um tronco caído), e o acampamento cercado dos saqueadores na margem norte, com duas entradas e o Brask, o Meio-Nome, no centro. Tem 14 pontos `monstro` com 29 monstros e nenhum ponto de entrada, renascimento ou NPC; desde a tarefa 8.5, tem o ponto `local` `ponte-do-tharn` no tabuleiro sul da ponte, em (80, 86), raio 2, e 4 pontos `coleta` de `junco-do-vau` no vau raso ((34, 72), (45, 76), (34, 84) e (45, 88), 30 s), **provisórios**. Três saídas de 8×2 tiles: a do sul leva aos Pastos do Moinho, chegando em (79, 4); a do noroeste leva às Colinas do Vigia, chegando em (120, 155), e deixou de ser reservada com a tarefa 8.1b; a do nordeste leva às Granjas Queimadas, chegando em (40, 155), e deixou de ser reservada com a tarefa 8.1c. A saída norte dos Pastos leva ao Vau, chegando em (80, 155), e deixou de ser reservada. Desde a #148 o Vau vem do gerador v2 e a chegada nele vinda dos Pastos é (63, 91); desde a #147 ela fica gravada em `data/geracao/zonas/pastos-do-moinho.json`.
- Desde a #149 as Colinas do Vigia vêm do gerador v2, em 96×96 (traçado em `docs/design/2026-12-03-valores-provisorios-colinas-do-vigia-v2.md`, com os mesmos ids de saídas e pontos); o parágrafo seguinte descreve o rascunho anterior. As Colinas do Vigia (`colinas-do-vigia`, níveis 5 a 7) seguiam a disposição da tarefa 8.1b (posições **provisórias**, `docs/design/2026-12-02-valores-provisorios-colinas-do-vigia.md`), só com grama, terra e pedra (`parede`) do tileset provisório: duas encostas de rocha de oeste a leste (fileiras 108 a 111 e 40 a 43), cada uma com duas passagens, para haver mais de um caminho entre as saídas; uma elevação cercada de rocha com duas rampas e, em cima dela, a ruína da torre de vigia, com paredes, porta, uma brecha e o interior livre; trilhas de terra que se cruzam. Têm 11 pontos `monstro` com 32 monstros (lobos das colinas em bandos pelas encostas, níveis 5 a 7, e acólitos do culto, nível 7, só na elevação, perto da torre) e nenhum ponto de entrada, renascimento, NPC ou local; desde a tarefa 8.5, têm um ponto `coleta` de `insignia-do-vigia` na trilha, ao pé da rampa sul da elevação, fora da torre, em (40, 100), 30 s (**provisório**). Três saídas: a do sul (8×2) volta ao Vau, chegando em (40, 4); a do leste (2×8) leva às Granjas Queimadas, chegando em (4, 80), e deixou de ser reservada com a tarefa 8.1c; a do norte (8×2) leva à Orla da Mata, chegando em (40, 155), e deixou de ser reservada com a tarefa 8.1d.
- Desde a #150 as Granjas Queimadas vêm do gerador v2, em 96×96, com luz ambiente cinzenta (`luz_ambiente`, não escura), manchas de terra queimada e cinzas, árvores secas, três granjas em ruína (carimbos `granja-queimada` e `celeiro-queimado`), lavouras mortas com espantalho (`espantalho-lavoura`), cercas caídas (`cerca-caida`) e o cemitério (`cemiterio`) no nordeste (traçado em `docs/design/2026-12-03-valores-provisorios-granjas-queimadas-v2.md`, com os mesmos ids de saídas e pontos); o Vau chega nelas em (40, 91), as Colinas em (4, 80) e a Orla em (40, 4). O parágrafo seguinte descreve o rascunho anterior. As Granjas Queimadas (`granjas-queimadas`, níveis 6 a 8) seguiam a disposição da tarefa 8.1c (posições **provisórias**, `docs/design/2026-12-02-valores-provisorios-granjas-queimadas.md`), só com grama, terra, pedra (`parede`) e madeira do tileset provisório: três granjas em ruína, com três casas de interior alcançável pela porta, dois celeiros desabados (blocos sólidos) e um celeiro com interior, porta e parede caída; campos de terra queimada com cercas caídas abertas; um pequeno cemitério murado com portão, brecha e lápides; e um anel de estradas de terra com uma travessa até a saída oeste. Não são zona segura. Têm 16 pontos `monstro` com 37 monstros (Mortos das Granjas nos campos e no cemitério, níveis 6 a 8; saqueadores em grupos de 2 ou 3 e saqueadores arqueiros dentro das casas e do celeiro, níveis 6 e 7) e nenhum ponto de entrada, renascimento ou NPC; desde a tarefa 8.5, têm o ponto `local` `casa-da-granja-norte` no interior da casa 1, em (58, 45), raio 3, um ponto `coleta` de `caixa-de-cartas` no canto noroeste dessa casa, em (54, 40), e 4 pontos `coleta` de `espiga-das-granjas` no campo sul ((66, 90), (78, 92), (66, 120) e (78, 122)), todos de 30 s e **provisórios**. Três saídas: a do sul (8×2) volta ao Vau, chegando em (120, 4); a do oeste (2×8) volta às Colinas do Vigia, chegando em (155, 80); a do norte (8×2) leva à Orla da Mata, chegando em (120, 155), e deixou de ser reservada com a tarefa 8.1d. Os testes específicos ficam em `tests/Valdren.Tests/GranjasQueimadasZoneTests.cs`.
- Desde a #151 a Orla da Mata vem do gerador v2, em 96×96, com luz ambiente escura (`luz_ambiente`) e o santuário do Arauto (carimbo `santuario-arauto`) numa clareira da mata do noroeste (traçado em `docs/design/2026-12-03-valores-provisorios-orla-da-mata-v2.md`, com os mesmos ids de saídas e pontos); as Colinas chegam nela em (15, 91) e as Granjas em (79, 91). O parágrafo seguinte descreve o rascunho anterior. A Orla da Mata (`orla-da-mata`, níveis 8 a 10) seguia a disposição da tarefa 8.1d (posições **provisórias**, `docs/design/2026-12-02-valores-provisorios-orla-da-mata.md`), só com grama, terra, pedra (`parede`) e árvore (`arvore`, GID 7) do tileset provisório: o começo do Bosque de Ysmer, com a mata fechando de sul para norte (tufos esparsos perto das saídas do sul, mata fechada do meio para o norte); trilhas de terra que ligam as saídas do sul à do norte por dois caminhos (oeste e leste); clareiras junto às trilhas; e, no meio da mata, o santuário escondido do culto, com muro de pedra, uma única entrada ao norte e interior amplo, numa clareira a que só se chega por um corredor estreito de grama a partir da trilha oeste. Não é zona segura. Tem 13 pontos `monstro` com 19 monstros (acólitos do culto nas clareiras das trilhas, níveis 8 a 10; guardiões de pedra no anel do santuário e na frente da entrada; o Arauto Cinzento, nível 10, no centro do santuário) e nenhum ponto de entrada, renascimento, NPC, local ou coleta. Três saídas de 8×2 tiles: a do sudoeste volta às Colinas do Vigia, chegando em (120, 4); a do sudeste volta às Granjas Queimadas, chegando em (40, 4); a do norte, para `bosque-de-ysmer`, fica `reservada` até essa zona existir (chegada provisória (80, 155)). Os testes específicos ficam em `tests/Valdren.Tests/OrlaDaMataZoneTests.cs`. Desde a #239, a Orla tem uma quarta saída, `saida_pedreira`, na borda leste (x = 94, y de 76 a 83, 2×8), para a Pedreira Velha, chegando em (4, 48); a Pedreira chega na Orla em (91, 80).
- Pontos de caça dos níveis 20 a 30 (#239, gerador v2, 96×96, traçado e valores **provisórios** em `docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md`), um ramal sem volta a partir da Orla da Mata, como a Vila:
  - **Pedreira Velha** (`pedreira-velha`, níveis 20 a 27): top spot solo, com 15 pontos `monstro` e 55 monstros (10 pontos de 4 cavadores mortos, níveis 20 a 24, e 5 pontos de 3 capatazes mortos, níveis 23 a 27), reaparecimento de 12 e 15 s, níveis subindo com a distância da chegada oeste; dois platôs de pedreira, sem carimbo. Saídas: `saida_orla` na borda oeste (x = 0, y de 44 a 51) para a Orla, chegando em (91, 80); `saida_guarnicao` na borda norte (x de 44 a 51, y = 0) para a Guarnição, chegando em (48, 91). Testes em `tests/Valdren.Tests/PedreiraVelhaZoneTests.cs`.
  - **Guarnição Caída** (`guarnicao-caida`, níveis 26 a 30): zona difícil de grupo, com luz ambiente cinzenta, a ruína de torre (carimbo `torre-ruina`) e 10 pontos `monstro` em bandos (6 de 3 ou 4 cavaleiros mortos e 4 de 2 ou 3 besteiros mortos, níveis 26 a 30), com o bônus de grupo `bonus_grupo_xp` = 30 e `bonus_grupo_loot` = 50. Uma saída, `saida_pedreira`, na borda sul (x de 44 a 51, y = 94), para a Pedreira, chegando em (48, 4). Testes em `tests/Valdren.Tests/GuarnicaoCaidaZoneTests.cs`.
- Desde a #150 nenhuma zona sai mais do script de rascunho: as seis vêm do gerador v2, e `tools/gerar-zonas-rascunho.cs` só grava o tileset provisório. O resto deste item descreve o estado anterior. Os rascunhos das seis zonas (Vila de Tharn, Pastos do Moinho, Vau do Tharn, Colinas do Vigia, Granjas Queimadas e Orla da Mata) e o tileset provisório eram gerados por `tools/gerar-zonas-rascunho.cs` (`dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>`). Os arquivos gerados ficam versionados e continuam editáveis no Tiled; rodar o script de novo sobrescreve as edições. Os testes em `tests/Valdren.Tests/TharnDraftZonesTests.cs` conferem as seis zonas, os de `tests/Valdren.Tests/VauDoTharnZoneTests.cs` conferem o traçado, as saídas e os pontos do Vau, os de `tests/Valdren.Tests/ColinasDoVigiaZoneTests.cs` conferem as encostas, a elevação, a torre, as saídas e os pontos das Colinas, os de `tests/Valdren.Tests/GranjasQueimadasZoneTests.cs` conferem as casas, os celeiros, o cemitério, as cercas, as saídas e os pontos das Granjas, os de `tests/Valdren.Tests/OrlaDaMataZoneTests.cs` conferem a mata, as trilhas, o santuário, o corredor escondido, as saídas e os pontos da Orla, e os de `tests/Valdren.Tests/ZoneContentTests.cs` conferem a integridade de todas as zonas de `data/zones/` (pontos e saídas livres, passagens com volta, ids nos dados e alcance).
- O gerador de zonas v2 (`tools/Valdren.ZoneGen`, issues #144 e #145) monta as zonas de 96×96 sempre com os três tilesets LPC (`lpc-terreno.tsj` com `firstgid` 1, `lpc-construcoes.tsj` com 1025 e `lpc-objetos-diversos.tsj` com 2049) e, só quando algum tile deles é usado (issue #202, em geral por um carimbo), com os três da vila de madeira (`lpc-vila-cercas.tsj` com `firstgid` 3073, `lpc-vila-decoracoes.tsj` com 3585 e `lpc-casas.tsj` com 4609), nas camadas `chao`, `chao_2`, `decoracao`, `objetos`, `acima` e `colisao`: terreno base, caminhos de terra, pontes ou vaus, vegetação do catálogo `lpc-objetos.json` (as bases bloqueiam pelo `colide`) e carimbos feitos à mão no Tiled. Grava as propriedades `gerador`, `provisorio` e `semente`; não sobrescreve zona marcada com `ajustada_a_mao`. Uso, configuração e regras em `docs/tecnico/2026-12-03-gerador-de-zonas.md`. Desde a #150, as seis zonas da região de Tharn vêm dele (issues #146 a #151), e desde a #239 também a Pedreira Velha e a Guarnição Caída.

## Como o servidor e o cliente usam a zona

- **Id da zona**: o nome do arquivo sem extensão (`vila-de-tharn`), a mesma convenção de `destino_zona`. Só é aceito `^[a-z0-9-]+$` (`ZoneAssets.IsValidZoneId`); o recurso da zona é `data/zones/<id>.tmj`.
- **Servidor, carga**: ao subir, carrega **todos** os `.tmj` de `data/zones/` ao lado do executável (o `Valdren.Server.csproj` copia os `.tmj` para a saída, e também os `.tsj` de `data/tilesets/` para `data/tilesets/`; os `.png` não, o servidor não precisa deles), cada um numa zona própria, com id igual ao nome do arquivo sem extensão (`WorldLoader`). Todas as zonas avançam no mesmo ciclo fixo. Depois de ler o mapa, o `WorldLoader` lê os tilesets dele (`ZoneTilesetLoader.LoadAll`, a partir do caminho lógico `data/zones/<id>.tmj`; a pasta-mãe de `data/zones/` faz o papel de `data/`, com cache por arquivo entre as zonas) e soma à grade os tiles com `colide` (`ZoneCollision.Apply`), antes de conferir entrada, pontos e saídas. `.tsj` ausente ou ilegível, `.tsj` inválido ou GID que não cabe nos tilesets encerra o servidor com mensagem em português que cita a zona (e o tileset) e código de saída 3. Cada zona usa essa grade combinada e o primeiro ponto `entrada`, se houver, como entrada; os pontos `monstro` são resolvidos contra `data/monsters.json`, os pontos `npc` contra `data/npcs.json` e os pontos `coleta` e `local` contra `data/items.json` e `data/quests.json` (o `WorldLoader` recebe os dados do jogo, já carregados antes). Id de arquivo fora de `^[a-z0-9-]+$`, mapa inválido, ponto `monstro`, `npc`, `coleta` ou `local` que não confere com os dados ou erro de leitura encerra o servidor com mensagem em português e código de saída 3.
- **Zona inicial**: `vila-de-tharn`, **provisória** e fixa em `src/Valdren.Server/Program.cs` até a persistência do personagem (marco 2). O jogador novo entra no ponto `entrada` dela. O ponto `entrada` só é exigido na zona inicial: zona inicial ausente, sem `entrada` ou com a entrada bloqueada encerra o servidor com código 3. Uma zona sem `entrada` (como os Pastos do Moinho) é aceita; só se chega nela por uma saída.
- **Validação das saídas**: ao subir, o servidor confere cada saída de cada zona: zona de destino carregada e tile de destino dentro da grade e livre. Saída inválida fica **inativa** (pisar nela não faz nada) e gera uma linha no console, citando a zona de origem, o retângulo e o destino. É o caso da única saída reservada: a da Orla da Mata para `bosque-de-ysmer` (uma linha de log).
- **Troca de zona**: quando o jogador **termina** um passo dentro do retângulo de uma saída ativa, sai da zona atual (os outros dela recebem `EntityDespawned`) e entra na zona de destino no tile (`destino_x`, `destino_y`), parado, com o mesmo id de entidade e o mesmo nome. A própria sessão recebe `ZoneChange(zona, x, y)` e depois um `EntitySpawned` para cada entidade da nova zona, incluindo a dela; os jogadores da zona de destino recebem o `EntitySpawned` do recém-chegado. O `ServerWelcome` não é reenviado. Os ids de entidade são únicos no servidor inteiro. A entidade tem o estado "em combate", que bloqueia a saída: em combate, terminar o passo na saída não troca de zona. O estado liga a cada ataque dado ou recebido e desliga 5 s (**provisório**, `ZoneOptions.CombatTimeoutMs`) depois do último; a troca de zona leva adiante o instante do último combate (ver `docs/tecnico/combate.md`).
- **Protocolo**: o `ServerWelcome` leva o id textual da zona (`ZoneId`); a mensagem `ZoneChange` (tag 105) avisa a troca de zona. Versão 3 do protocolo.
- **Cliente**: os `.tmj` de `data/zones/` e os `.tsj` e `.png` de `data/tilesets/` entram no assembly do cliente como **recursos embutidos** (`EmbeddedResource` em `client/Valdren.Client.csproj`, nome lógico igual ao caminho relativo, por exemplo `data/zones/vila-de-tharn.tmj`). Assim funcionam no editor e no export, sem cópia manual e sem duplicar arquivos em `client/`. Ao receber o `ServerWelcome`, o `ZoneView` confere o id, lê o mapa e os tilesets com os mesmos leitores do servidor, monta um `TileSet` em tempo de execução (um `TileSetAtlasSource` por tileset, tile 32×32, PNG carregado com `Image.LoadPngFromBuffer`) e desenha um `TileMapLayer` por camada presente, com filtro de textura nearest, nesta ordem de filhos: `chao`, `chao_2` e `decoracao` com `ZIndex` −1 (por baixo de tudo); `objetos` com Y-sort e `ZIndex` 0, na mesma ordenação dos bonecos (`World`, `World/ZoneView` e `World/Avatars` têm `y_sort_enabled`; a célula conta pelo centro do tile e o boneco pela própria posição Y, e no empate o boneco fica na frente, `ZoneDepth`); `acima` com `ZIndex` 5, por cima dos bonecos e abaixo da mira de área (6), dos nomes e marcadores de missão (7) e dos números de dano (10). Quando o próprio jogador está embaixo do `acima` (tile dele ou o de cima com tile na camada, `ZoneDepth.IsUnderAbove`), um shader deixa a camada semitransparente num círculo em volta dele, com transição suave, e ela volta a ficar opaca quando ele sai. Camada opcional ausente não cria nó. Os tiles animados são desenhados por tiras (ver `animation` em "Tilesets"). Os tilesets são lidos pelo mesmo `ZoneTilesetLoader` do servidor, e a grade guardada (usada pelo minimapa e pela câmera) é a combinada pelo `ZoneCollision`, igual à do servidor. Os bits de espelhamento continuam ignorados. Valores provisórios em `docs/design/2026-12-03-valores-provisorios-terreno-no-cliente.md`. Id inválido, recurso ausente ou arquivo fora do formato volta à tela inicial com o aviso "Não foi possível carregar a zona." e registra o detalhe no log.
- **Cliente, troca de zona**: ao receber o `ZoneChange`, o cliente mostra uma tela de carregamento (texto "Carregando a zona...", duração mínima **provisória** de 0,3 s), apaga todos os bonecos da zona anterior (inclusive o próprio; o `EntitySpawned` seguinte o recria com a câmera), zera a direção enviada e monta a nova zona pelo `ZoneView`. Enquanto a tela de carregamento está visível, o cliente não envia `MoveIntent`. Falha ao carregar a nova zona volta à tela inicial com "Não foi possível carregar a zona.".
- **Cliente, câmera e minimapa**: a câmera fica presa ao próprio boneco, segue com suavização (velocidade **provisória** 8) e tem limites iguais às bordas da zona em pixels (0, 0, largura × 32, altura × 32, por `CameraBounds`), para a tela não mostrar o vazio além do mapa; ao entrar e ao trocar de zona ela começa já sobre o jogador. O minimapa é refeito a cada zona por `MinimapTerrain` (biblioteca compartilhada): todo tile dentro do retângulo de uma saída aparece como saída, mesmo bloqueado (classificação do `ZoneMinimap`); os outros pegam a cor média, ponderada pelo alfa, do tile visível mais de cima (`acima`, `objetos`, `decoracao`, `chao_2`, `chao`; tile com menos de 50% de cobertura de alfa passa para a camada de baixo, `TileAverageColor`), e os bloqueados pela grade combinada (camada `colisao` e tiles com `colide`) saem escurecidos. Assim água, caminho, construção e mata ficam distinguíveis (até a #234, com a cor média; ver a nota no fim deste item). Tile sem cor de nenhuma camada volta às cores livre e bloqueado. O marcador do próprio jogador acompanha a posição do boneco. Desde a 6.4, o minimapa também mostra os NPCs da zona (pontos `npc`), os marcadores "!" e "?" recebidos do servidor (`NpcQuestMarker`) acima deles e os pontos `local` da zona atual dos objetivos `ir_ate` ativos e incompletos, como um quadrado vazado do tamanho do `raio` (ver `docs/tecnico/interface-de-missoes.md`). A tecla M (tecla física) esconde e mostra o minimapa em jogo. Cores, escala e margem são **provisórias** (`docs/design/2026-12-02-valores-provisorios-camera-e-minimapa.md`). **Desde a #234**, o minimapa é redondo e fica no canto inferior direito, e a imagem é detalhada: 4 px por tile, com as miniaturas das camadas compostas de baixo para cima (`TileMiniature` e `MinimapTerrain.ComposeDetailed`), em vez da cor média do tile de cima; ver `docs/tecnico/minimapa.md`.
- **Cliente, iluminação** (issue #143): depois de montar a zona, o `ZoneView` junta as luzes (`ZoneLights.Collect`: os pontos `luz` e uma luz no centro de cada célula cujo tile tem `luz`) e guarda a `luz_ambiente`; o `ZoneLighting`, filho de `World`, as recebe a cada zona. Com `luz_ambiente`, ele cria um `CanvasModulate` com essa cor, que escurece só o canvas do mundo; sem ela, não cria nada (luz de dia, igual a antes). As telas de entrada, o HUD, as janelas, o minimapa e a tela de carregamento ficam em `CanvasLayer` e não escurecem. Cada luz é um `PointLight2D` com uma textura radial gerada em código (`GradientTexture2D` de 256 px, branco no centro a transparente na borda, sem arquivo de arte), raio em pixels = `raio × 32`, cor da luz e energia 1,0 multiplicada pela oscilação de `ZoneLights.Flicker` (± 8 %, dois senos de 1,3 e 2,9 Hz, fase pela posição; a escala da textura oscila ± 2 %). Um conjunto fixo de 30 `PointLight2D` é reaproveitado a cada quadro para as luzes escolhidas por `ZoneLights.SelectVisible` (as que tocam o retângulo da câmera aumentado pelo raio, as mais próximas do centro primeiro), mais uma do jogador. Em zona escura (`ZoneLights.IsDark`: luminância da `luz_ambiente` abaixo de 0,5), o próprio boneco carrega uma luz fraca (raio 3 tiles, `#FFF0D2`, energia 0,6, sem oscilação); em zona clara ou sem `luz_ambiente`, não. Para nomes, marcadores de missão, números de dano e mira de área continuarem legíveis no escuro, o cliente aplica nesses nós um `SelfModulate` igual a 1 dividido pela cor ambiente, por canal, com teto 8 (`ZoneLights.ReadabilityCompensation`), e os tira das luzes (`LightMask` 0). Trocar de zona ou voltar à tela inicial tira a luz ambiente e apaga todas as luzes. Todos os valores são **provisórios** (`docs/design/2026-12-03-valores-provisorios-iluminacao.md`).

## Unidades

- No arquivo, posições e tamanhos de objetos estão em **pixels**; no resultado, em **tiles**.
- Conversão por 32: saídas dividem `x`, `y`, `width` e `height` por 32 (são múltiplos exatos); pontos usam `floor(x / 32)` e `floor(y / 32)`, ou seja, o tile em que o ponto cai.
- Origem no **canto superior esquerdo** do mapa: x cresce para a direita, y para baixo. É a mesma convenção do `ZoneGrid`.

## O que fica fora

- Grupos de camadas (as camadas dentro de um grupo não são lidas).
- Tilesets embutidos no mapa e tilesets de coleção de imagens.
- Desenho de tiles espelhados ou girados (os bits são ignorados).
- Mapas infinitos.
- Sombras projetadas pelas luzes (`LightOccluder2D`) e ciclo de dia e noite: a `luz_ambiente` é fixa por zona.
- Camadas em base64 ou com compressão.
- Orientações diferentes de ortogonal (isométrica, hexagonal, escalonada) e tiles diferentes de 32×32.
- Outra duração para o bloqueio de troca de zona depois do combate: hoje ele dura o mesmo que o estado "em combate" (5 s, **provisório**, `ZoneOptions.CombatTimeoutMs`); um tempo próprio para as saídas, se o Lucas quiser, é ajuste futuro.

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

Resultado: grade 2×2 com o tile (1, 0) bloqueado; uma saída no tile (0, 1), de 1×1, para o tile (1, 2) da zona `teste_a`; um ponto de entrada no tile (0, 0). O `valida.tmj` dos testes tem um exemplo completo, como o Tiled salva; o `luzes.tmj` tem a `luz_ambiente` e pontos `luz`.
