# Valores provisórios do minimapa redondo

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores de interface da issue #234 (minimapa redondo e detalhado no canto inferior direito, com a missão atual logo abaixo). Nenhum é número de balanceamento nem texto de jogo novo; ficam em constantes marcadas `PROVISÓRIO` no cliente (`client/Minimap.cs`, `client/ZoneView.cs`, `client/Screens/QuestTracker.cs`) e na biblioteca compartilhada (`src/Valdren.Shared/Interface/MinimapLayout.cs` e `MinimapView.cs`). Nenhum arquivo de `data/` mudou: são valores de interface, como os do minimapa antigo e os da barra de ação. Como o minimapa funciona está em `docs/tecnico/minimapa.md`.

## Decisões

**Decidido pelo Lucas (2026-12-03, corpo da issue):** o minimapa é redondo e detalhado (imagem reduzida do próprio mapa), fica no canto inferior direito, tem zoom, uma barra no alto e os marcadores do jogador com seta de direção, do grupo, dos NPCs com destaque de missão, das saídas e do objetivo da missão atual; logo abaixo vem a missão atual, com o nome e o próximo passo.

**Decidido por delegação (2026-12-03, comentário "Missão: decisão" da issue), a revisar:**

- A missão atual embaixo do minimapa **substitui** o rastreador do alto à direita.
- Os botões são zoom +, zoom − e centralizar. O mapa grande entra quando existir; mostrar ou esconder marcadores fica fora.
- A barra do alto mostra só o nome da zona, porque o jogo não tem ciclo de dia e noite.

**Decorrentes, decididas por delegação no plano, a revisar:**

- Arrastar o círculo desloca a vista, para o botão centralizar ter efeito.
- O clique sem arrasto anda até o ponto pelo mesmo A* do clique no chão (#228).
- O clique no minimapa para o macro de caça antes de andar, como o clique no chão (#232).
- A área de caça da #232 não aparece no minimapa nesta issue.
- O painel da missão atual continua visível quando a tecla M esconde o minimapa.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Resolução da imagem do mapa | 4 px por tile (384×384 numa zona de 96×96), com a miniatura do tile por média de blocos 8×8 | `ZoneView.MinimapCellsPerTile`, `TileMiniature` | Mostra caminho, água, casas e árvores sem pesar; o tile de 32 px divide exato |
| Níveis de zoom | 1, 2 e 4 px por tile, com padrão 2; cada nível tem imagem própria, reduzida da de 4 px | `MinimapView.ZoomLevels`, `DefaultZoomIndex` | Em 2, o círculo de 128 px mostra 64 tiles, pouco mais que o dobro da largura do mundo visível (30 tiles); reduzir antes evita serrilhado com filtro nearest |
| Diâmetro do mapa e moldura | 128 px, com moldura de 6 px (externo 140) | `MinimapLayout.MapDiameter`, `FrameWidth` | Cabe na coluna de 160 à direita da barra de ação |
| Coluna do minimapa | x 792..952, base em y 532, margem 8 | `MinimapLayout.Margin`, `ColumnWidth` | Margem igual à do resto do HUD; 76 px à direita do fundo da barra de ação (x 716) |
| Folga entre as peças | 4 px (barra do nome e círculo; círculo e missão atual) | `MinimapLayout.Gap` | Separa sem gastar altura |
| Barra do nome | 140 × 20 (x 802..942, y 304..324), fundo marrom escuro translúcido com borda bege de 1 px, nome em bege claro na fonte do tema em tamanho 13 | `MinimapLayout.ZoneBarWidth`, `ZoneBarHeight`; `Minimap.ZoneBarColor`, `FrameLightColor`, `ZoneNameColor`, `ZoneNameFontSize` | Tons do `panel_brown` do kit Kenney (CC0, já registrado), o mesmo do fundo da barra de ação; a 9-slice de 16 px não cabe em 20 px de altura |
| Moldura | anel marrom `#7a5534` com filete bege `#e8d3a8` por dentro e contorno `#1c130b` de 1 px por fora, desenhado em código | `Minimap.FrameColor`, `FrameLightColor`, `FrameOutlineColor` | O kit não tem moldura redonda; arte em código é provisória |
| Botões | 3 círculos de 20 px com o centro na borda externa da moldura (raio 70), a 150° (zoom +), 180° (zoom −) e 210° (centralizar), desenhados em código: "+", "−" e uma mira (círculo com cruz); o de zoom no limite fica apagado | `MinimapLayout.ButtonSize`, `ButtonOrbit`, `ZoomInAngle`, `ZoomOutAngle`, `CenterAngle`; `Minimap.ButtonColor`, `ButtonHoverColor`, `ButtonGlyphColor`, `ButtonDisabledGlyphColor` | Lado esquerdo do círculo, longe da borda da tela; sem depender de glifo que a fonte pode não ter |
| Cor fora da zona | `#101010` opaco | `Minimap.OutsideColor` | Separa a borda do mapa do recorte transparente |
| Seta do jogador | triângulo de 7 px na cor `EntityAvatar.SelfColor`, contorno `SelfOutlineColor`, nas 4 direções do `Facing`; presa à borda quando o deslocamento o tira da vista | `Minimap.ArrowSize`, `MarkerColor`, `MarkerOutlineColor`; `MinimapGeometry.Arrow` | Mantém a identidade do marcador antigo e mostra a direção |
| Objetivo da missão atual | losango de 7 px em amarelo `#f0d040` (cor do nome da missão), contorno escuro, no centro da área mais próxima; preso à borda quando fora | `Minimap.QuestGoalSize`, `QuestGoalColor`; `MinimapGeometry.NearestAreaCenter` | Liga o marcador ao painel da missão |
| NPC, "!" e "?", grupo, `local`, destino da caminhada, saídas | mesmas cores e tamanhos de antes; o quadrado do `local` e o da área da caminhada crescem com o zoom | `Minimap` | Sem mudança de identidade |
| Fundo e escurecimento | fundo livre `#3a5a2a` ou bloqueado `#2a2a2a` sob as miniaturas; tile bloqueado escurecido por 0,7; saída inteira em `#e0c040` | `Minimap.Palette`, `MinimapTerrain.ComposeDetailed` | As cores de sempre; as miniaturas são compostas por alfa de baixo para cima |
| Limiar de arrasto | 3 px | `MinimapView.DragThreshold` | Separa clique (andar) de arrasto (deslocar) |
| Painel da missão atual | 160 × 60 (x 792..952, y 472..532), fundo preto a 50 %, folga interna de 4; nome em amarelo `#f0d040` tamanho 14, 1 linha com reticências; próximo passo em tamanho 12, até 2 linhas | `MinimapLayout.QuestPanelHeight`; `QuestTracker.BackgroundColor`, `Padding`, `TitleColor`, `TitleFontSize`, `LineFontSize`, `StepMaxLines` | Cabe embaixo do círculo; a cor é a do rastreador antigo. O tamanho 14 do nome foi escolhido na implementação, para nome e 2 linhas caberem em 60 px |
| Qual é a "missão atual" | a primeira ativa, na ordem recebida do servidor | `ClientQuestState.Current` | Só há a cadeia principal; as outras continuam no diário (L) |
| Zoom e deslocamento | o zoom vale enquanto o cliente está aberto; o deslocamento zera na troca de zona e no botão centralizar | `Minimap.SetZone`, `MinimapView.Center` | Simples; nada é salvo |

Nenhum texto de jogo novo: o painel usa os textos que já existem em `QuestTexts` (a linha do objetivo e "Pronta: fale com <NPC>."), e o nome da zona vem de `ZoneDisplayNames`.

## O que fica de fora

- Mapa grande da zona (tecla própria): quando existir.
- Mostrar ou esconder tipos de marcador.
- A área de caça da #232 no minimapa.
- Outros jogadores e PK (depois do nível 30).
- Seta até um objetivo de outra zona: o losango só aparece com área na zona atual.
