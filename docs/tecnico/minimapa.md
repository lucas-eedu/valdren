# Minimapa

Status: issue #234. O minimapa é redondo e detalhado e fica no canto inferior direito, com a missão atual logo abaixo; ele substituiu o minimapa quadrado de 1 px por tile do alto à direita e o rastreador de missões. Tudo no cliente: **o servidor e o protocolo não mudam**. Valores provisórios em `docs/design/2026-12-04-valores-provisorios-minimapa-redondo.md`; o que é decidido pelo Lucas e o que é por delegação está lá.

## Peças

| Peça | Onde | O que faz |
| --- | --- | --- |
| Miniatura do tile | `src/Valdren.Shared/World/TileMiniature.cs` | Reduz um tile do atlas a N × N células (média de cor ponderada pelo alfa e alfa médio), com margem e espaçamento do tileset |
| Imagem | `src/Valdren.Shared/World/MinimapImage.cs` | RGBA empacotado (`0xRRGGBBAA`); `Downscale(fator)` reduz por média de blocos |
| Composição | `MinimapTerrain.ComposeDetailed` | Monta a imagem da zona com N px por tile |
| Vista | `src/Valdren.Shared/Interface/MinimapView.cs` | Zoom, deslocamento do arrasto e conversão entre tile e ponto |
| Recorte | `src/Valdren.Shared/Interface/MinimapViewport.cs` | Copia o círculo do nível de zoom para uma imagem quadrada |
| Geometria | `src/Valdren.Shared/Interface/MinimapGeometry.cs` | Seta do jogador, pontos do círculo (botões) e centro da área mais próxima |
| Disposição | `src/Valdren.Shared/Interface/MinimapLayout.cs` | Retângulos das peças, presos ao canto inferior direito |
| Texto da missão | `QuestTexts.NextStep` e `ClientQuestState.Current` | Próximo passo e missão atual |
| Cliente | `client/Minimap.cs`, `client/ZoneView.cs`, `client/Screens/QuestTracker.cs`, `client/Main.cs` | Desenho, mouse e ligação com a caminhada e o macro de caça |

Toda a lógica pura fica em `Valdren.Shared`, com testes; o cliente só desenha e liga os eventos. Nenhum script novo no cliente: os botões, o círculo e os marcadores são desenhados dentro do `Minimap`.

## Composição da imagem

O `ZoneView`, ao montar a zona, chama `MinimapTerrain.ComposeDetailed` com 4 células por tile (`ZoneView.MinimapCellsPerTile`): 384×384 px numa zona de 96×96. As miniaturas são calculadas só para os tiles usados, com cache por (tileset, id). Tileset cujo tile não divide em 4 × 4 blocos usa a cor média do tile (`TileAverageColor`) em todas as células.

Regras de cada tile:

1. Tile dentro do retângulo de uma saída (`ZoneMinimap`): todas as células com a cor de saída.
2. Senão, começa no fundo livre ou bloqueado (pela grade combinada do `ZoneCollision`) e compõe "por cima", com alfa, as miniaturas das camadas, de baixo para cima, na ordem de `ZoneMap.DrawLayers()` (`chao`, `chao_2`, `decoracao`, `objetos`, `acima`). Camada ausente, GID vazio ou tile todo transparente não muda nada.
3. Tile bloqueado na grade sai escurecido (`BlockedShade`, 0,7).
4. O resultado é sempre opaco.

O `MinimapTerrain.Compose` antigo (cor média do tile de cima, 1 px por tile) continua na biblioteca, sem uso no cliente.

## Zoom e recorte

- Níveis de zoom: 1, 2 e 4 px por tile, com padrão 2. O `Minimap` guarda uma imagem por nível: a de 4 px e as reduzidas por `Downscale(2)` e `Downscale(4)`. `ZoomIn` e `ZoomOut` param nas pontas.
- O centro da vista é o jogador mais o deslocamento do arrasto, limitado à zona (`MinimapView.ViewCenter`); sem boneco, o meio da zona.
- A textura do círculo (128×128, filtro nearest) é refeita com `MinimapViewport.Render` e `ImageTexture.Update` só quando o centro, arredondado a pixels do nível, ou o zoom mudam. O pixel cujo centro fica fora do círculo sai transparente; dentro dele e fora da zona, `#101010`; o resto copia 1:1 o pixel do nível.
- O zoom vale enquanto o cliente está aberto; o deslocamento zera na troca de zona e no botão centralizar.

## Marcadores

Posições por `MinimapView.ToView` (deslocamento em px a partir do centro do círculo, com o centro do tile em +0,5), desenhadas por cima da textura:

- **Pontos `local`** dos objetivos `ir_ate` ativos (quadrado vazado de `(2·raio+1)` tiles, vezes o zoom) e **destino da caminhada automática** (ponto no tile, quadrado vazado na área), só com o centro dentro do círculo.
- **NPCs** (pontos `npc` do mapa) e os **"!" e "?"** recebidos do servidor, logo acima do NPC, só dentro do círculo.
- **Grupo**: os membros na zona atual (`PartyMapPoints`), só dentro do círculo.
- **Objetivo da missão atual**: losango amarelo no centro da área mais próxima do jogador (`QuestDestinations` da `ClientQuestState.Current`, só as áreas da zona atual, e `MinimapGeometry.NearestAreaCenter`); fora do círculo, fica preso à borda (`MinimapView.ClampToCircle`).
- **Jogador**: seta (`MinimapGeometry.Arrow`) na direção do `Facing` do próprio boneco; presa à borda quando o deslocamento o tira da vista.
- **Saídas**: na cor do terreno (amarelo).

Fora do minimapa: outros jogadores, PK e a área de caça da #232 (a marca dela continua no mundo, `_huntMarker`).

## Mouse e teclado

- Só o círculo, os botões e a barra do nome pegam o mouse (`_HasPoint`); o resto do retângulo do nó deixa o clique passar para o mundo.
- **Roda** sobre o círculo: zoom.
- **Botões**: zoom +, zoom − e centralizar (zera o deslocamento).
- **Arrastar** o círculo com o botão esquerdo: desloca a vista (o mapa acompanha o mouse). Vira arrasto a partir de 3 px (`MinimapView.IsDrag`).
- **Clique sem arrasto** no círculo: avisa `Minimap.TileClicked` com o tile (`MinimapView.FromView`; fora do círculo ou da zona, nada). A cena principal faz como o clique no chão: só com `CanTarget()`, **para o macro de caça** (`StopHunt`) e anda até o tile pelo mesmo A* (`WalkToTile`; tile bloqueado dá "Não há caminho até lá.").
- **Tecla M**: liga e desliga o minimapa. O painel da missão atual não depende dele e continua visível.

## Painel da missão atual

O `QuestTracker` virou o painel da missão atual (160 × 60, embaixo do círculo): o nome da `ClientQuestState.Current` (a primeira ativa na ordem recebida) e o próximo passo (`QuestTexts.NextStep`: a linha do primeiro objetivo incompleto, com o mesmo texto do diário, ou "Pronta: fale com <NPC>."). Sem missão ativa, fica escondido. O duplo clique nele dispara `QuestActivated(questId)`, que começa a caminhada automática da #228 e para antes o macro de caça. Ver `docs/tecnico/interface-de-missoes.md`.

## Disposição

Presa ao canto inferior direito, com margem de 8 px (`MinimapLayout.For`; o cliente usa `Minimap.AnchorToBottomRight`, no molde do `ActionBarHud.AnchorToCenterBottom`). Na base 960×540:

| Peça | Posição |
| --- | --- |
| Barra do nome da zona | x 802..942, y 304..324 |
| Círculo (mapa de 128 e moldura de 6) | x 802..942, y 328..468, centro (872, 398) |
| Zoom + (150°) | x 801..821, y 353..373 |
| Zoom − (180°) | x 792..812, y 388..408 |
| Centralizar (210°) | x 801..821, y 423..443 |
| Missão atual | x 792..952, y 472..532 |

Nada disso cruza o chat (x 8..388, y 268..428), o nível e a experiência (x 8..228, y 488..532) nem as peças do `ActionBarLayout` (a barra com o fundo 9-slice até x 716, vida, mana, buffs e avisos até x 712). Em janelas maiores, a barra de ação fica presa ao centro de baixo e o minimapa ao canto de baixo à direita, e a distância entre eles só cresce. O inventário, o diário e o painel da caça são janelas (camada 6) e ficam por cima, como já ficam sobre o HUD.

## Testes

- `TileMiniatureTests`: tile sólido, média por bloco, peso do alfa, célula transparente, tile todo transparente, margem e espaçamento, tile que não divide e buffer curto.
- `MinimapImageTests`: redução por média de blocos, fator 1, tamanho que não divide e quantidade de pixels.
- `MinimapTerrainTests`: os testes do `Compose` antigo e os do `ComposeDetailed` (N px por tile, célula por pixel, composição por alfa de baixo para cima, camada opaca por cima, fundo com miniatura transparente, bloqueado escurecido, saída, resultado opaco e miniatura de tamanho errado).
- `MinimapViewTests`: níveis e limites do zoom, arrasto dividido pelo zoom, centralizar, centro limitado à zona, conversão nos dois sentidos, ponto fora do círculo ou da zona, `ClampToCircle` e limiar de arrasto.
- `MinimapViewportTests`: cantos transparentes, cópia 1:1, canto do recorte arredondado para baixo, cor de fora da zona e o círculo pixel a pixel.
- `MinimapGeometryTests`: seta nas 4 direções, pontos do círculo com y para baixo e o objetivo mais próximo com desempate.
- `MinimapLayoutTests`: as posições em 960×540, tudo dentro da tela e fora do chat, do nível e da experiência e das peças reais do `ActionBarLayout` (com o fundo crescido de 4 px); em 1280×720, os mesmos tamanhos presos ao canto, sem cruzar a barra.
- `ActionBarLayoutTests`: a barra não cobre o minimapa nem a missão atual, pelo `MinimapLayout`.
- `QuestTextsTests` (`NextStep`) e `ClientQuestStateTests` (`Current`).
- O desenho e o mouse não têm teste automático (o Godot não roda na esteira); o roteiro manual vai no PR.
