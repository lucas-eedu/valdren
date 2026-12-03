# Valores provisórios da iluminação das zonas

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores da issue #143 (luz ambiente por zona, fontes de luz do Tiled e dos tiles, luz do jogador no escuro). Nenhum é número de balanceamento nem texto de jogo. Ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/World/ZoneLights.cs` e `client/ZoneLighting.cs`, e no `data/tilesets/lpc-construcoes.tsj` (tile da chama da tocha). O formato está em `docs/tecnico/formato-de-zona.md`.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Formato das propriedades | mapa `luz_ambiente` (color); ponto `tipo = luz` com `raio` (int, tiles) e `cor` (color); tile `luz` (color) e `luz_raio` (int, tiles) | `TmjZoneReader`, `TsjTilesetReader` | Nomes da issue; seguem o padrão em português minúsculo do formato. `raio` já existe nos pontos com o mesmo sentido de "em tiles". Trocar depois é renomear constante e propriedade no Tiled |
| Alfa da cor do Tiled | ignorado | `ZoneColor.TryParseTiled` | O Tiled grava `#AARRGGBB`; a intensidade fica na energia da luz, mais simples de ajustar |
| Raio padrão do ponto `luz` | 4 tiles | `ZoneLights.DefaultRadiusTiles` | Ilumina uma clareira pequena em volta de um braseiro |
| Raio padrão do tile com `luz` sem `luz_raio` | 4 tiles (o mesmo do ponto) | `ZoneLights.DefaultRadiusTiles` | Um valor só para os dois casos; a tocha declara o dela |
| Cor padrão do ponto `luz` | `#FFB45A` (laranja quente) | `ZoneLights.DefaultColor` | Cor de fogo, o caso comum (fogueiras, braseiros, tochas) |
| Luz da `tocha` (tile da chama, id 733) | `luz` `#FFB45A`, `luz_raio` 3 | `data/tilesets/lpc-construcoes.tsj` | Tocha ilumina menos que fogueira |
| Luz da fogueira (tile 776 de `lpc-vila-decoracoes`, #148) | `luz` `#FFB45A`, `luz_raio` 3 | `data/tilesets/lpc-vila-decoracoes.tsj` | Mesma cor e raio da chama da tocha, como pede o plano da #148; vale em todo carimbo que usa o tile (lista em `docs/design/2026-12-03-valores-provisorios-vau-do-tharn-v2.md`) |
| Energia de cada luz | 1,0 | `ZoneLighting.LightEnergy` | Valor neutro do Godot |
| Oscilação | energia × (1 + 0,08 × média de dois senos de 1,3 Hz e 2,9 Hz), fase pela posição; escala da textura ± 2% | `ZoneLights.Flicker`, `FlickerScale` | "Leve oscilação" da issue: perceptível, sem piscar; fase diferente evita todas as chamas em sincronia |
| Limiar de zona escura | luminância da `luz_ambiente` abaixo de 0,5 | `ZoneLights.DarkLuminanceThreshold` | Abaixo da metade da luz de dia o jogador já perde o entorno |
| Luz ambiente da Orla da Mata (#151) | `#ff5a6478` (RGB 90, 100, 120), luminância por volta de 0,39 | `luzAmbiente` em `data/geracao/zonas/orla-da-mata.json`, gravada como `luz_ambiente` em `data/zones/orla-da-mata.tmj` | Azul-acinzentado de mata fechada, abaixo do limiar: a zona é escura e o jogador ganha a luz fraca; os braseiros laranja do santuário se destacam. Uma cor só para a zona inteira (o sul, mais aberto, também fica escuro) |
| Luz ambiente das Granjas Queimadas (#150) | `#ffa09888` (RGB 160, 152, 136), luminância por volta de 0,60 | `luzAmbiente` em `data/geracao/zonas/granjas-queimadas.json`, gravada como `luz_ambiente` em `data/zones/granjas-queimadas.tmj` | Cinza de cinzas, levemente quente: mais escura que o dia e mais clara que a Orla, acima do limiar, então a zona **não** é escura e o jogador não ganha a luz fraca. Uma cor só para a zona inteira |
| Luz do jogador | raio 3 tiles, cor `#FFF0D2` (branco quente), energia 0,6, sem oscilação | `ZoneLighting.PlayerLight*` | "Luz fraca para nunca ficar sem ver": mostra o boneco e os tiles vizinhos sem apagar o clima |
| Limite de luzes de zona ativas | 30 (mais a do jogador) | `ZoneLighting.MaxZoneLights` | Meta de desempenho da issue; mantém o total baixo para o renderizador de compatibilidade |
| Margem da escolha das luzes visíveis | retângulo da câmera aumentado pelo raio de cada luz | `ZoneLights.SelectVisible` | Luz fora da tela mas cujo brilho entra nela continua acesa |
| Textura da luz | `GradientTexture2D` radial de 256 px, branco no centro a transparente na borda | `ZoneLighting.TextureSize` | Gerada em código, sem arquivo de arte nem licença |
| Legibilidade no escuro | nomes, marcadores de missão, números de dano e mira com `SelfModulate` = 1 ÷ cor ambiente, por canal, com teto 8, e fora das luzes (`LightMask` 0) | `ZoneLights.ReadabilityCompensation`, `MaxReadabilityCompensation` | Desfaz o escurecimento do `CanvasModulate` só nesses nós; o teto 8 cobre um canal da luz ambiente de até 32/255 |

## O que fica de fora

- Ciclo de dia e noite: a `luz_ambiente` é fixa por zona.
- Aplicar `luz_ambiente` e pontos `luz` nas outras zonas do jogo (issues de zona refeita). A Orla da Mata já tem a dela desde a #151 e as Granjas Queimadas desde a #150 (linhas acima); os pontos `luz` continuam recusados pelo gerador v2.
- Sombras projetadas.
- Arte de fogueira (entra com `luz` no tile quando houver).
