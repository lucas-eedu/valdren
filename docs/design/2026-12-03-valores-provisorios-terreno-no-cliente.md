# Valores provisórios do terreno no cliente

Data: 2026-12-03

Status: **proposta provisória, a revisar pelo Lucas.** Valores de interface da issue #142 (o cliente desenha as camadas v2 da zona, com profundidade, tiles animados e minimapa colorido). Nenhum é número de balanceamento nem texto de jogo. Ficam em constantes marcadas `PROVISÓRIO` no cliente (`client/ZoneView.cs`, `client/Minimap.cs`, `client/EntityAvatar.cs` e `client/Main.cs`) e em `src/Valdren.Shared/World/TileAverageColor.cs`.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Transparência do `acima` com o jogador embaixo | sim, só num círculo em volta do jogador (não a camada inteira) | shader de `ZoneView` | Sem isso o jogador some sob copas e telhados. O círculo evita que todos os telhados da tela fiquem transparentes de uma vez |
| Regra de "embaixo" | `acima` no tile do jogador ou no tile logo acima | `ZoneDepth.IsUnderAbove` | O boneco LPC ocupa cerca de dois tiles de altura, e a cabeça fica no tile de cima |
| Raio do círculo | 48 px (1,5 tile), em volta do centro do boneco subido 16 px até o meio do corpo | `ZoneView.AboveFadeRadius`, `AboveFadeLift` | Mostra o boneco inteiro sem abrir um buraco grande na copa |
| Alfa dentro do círculo | 0,35 | `ZoneView.AboveFadeAlpha` | Deixa ver o boneco sem perder a forma da copa |
| Tempo da transição | 0,15 s | `ZoneView.AboveFadeSeconds` | Suave, sem atrasar a leitura |
| Z das camadas | chão −1, `objetos` 0 (Y-sort), `acima` 5, mira 6, nomes e marcador de missão 7, números de dano 10 (já existente) | `ZoneView.GroundZIndex`, `AboveZIndex`, `Main.AimZIndex`, `EntityAvatar.NameZIndex` | Nomes, mira e dano ficam legíveis por cima das copas e telhados |
| Empate de profundidade (mesma fileira) | o boneco fica na frente | `ZoneDepth.EntityDrawsInFront` | O boneco não fica num tile que colide. O empate só acontece em objeto que não colide, e aí é melhor ver o boneco |
| Cor do tile no minimapa | média das cores do tile ponderada pelo alfa | `TileAverageColor` | Funciona com qualquer tileset (LPC e provisório) sem marcar tile a tile nos `.tsj` |
| Limiar de tile "transparente" | alfa médio abaixo de 50% passa para a camada de baixo | `TileAverageColor.MinCoverage` | Flores e enfeites pequenos não pintam o tile inteiro |
| Escurecimento dos bloqueados | multiplicar a cor por 0,7 | `Minimap.BlockedShade` | Separa a mata e as construções da grama e do caminho |
| Ordem das camadas no minimapa | `acima`, `objetos`, `decoracao`, `chao_2`, `chao` | `MinimapTerrain` | É o que se vê de cima, como na tela |

As cores livre, bloqueado e saída continuam as de `docs/design/2026-12-02-valores-provisorios-camera-e-minimapa.md`; livre e bloqueado agora só valem para o tile sem cor de nenhuma camada.

> **Desde a #234 (2026-12-04):** o minimapa usa a imagem detalhada (4 px por tile), com as miniaturas das camadas compostas por alfa de baixo para cima sobre o fundo livre ou bloqueado; a cor média do tile de cima e o limiar de 50 % só valem para tileset cujo tile não divide em 4 × 4 blocos. O escurecimento dos bloqueados (0,7) continua. Ver [valores provisórios do minimapa redondo](2026-12-04-valores-provisorios-minimapa-redondo.md).

## O que fica de fora

- Desenho de tiles espelhados ou girados (os bits continuam ignorados).
- Transparência do `acima` para outros jogadores (só o próprio jogador abre o círculo).
