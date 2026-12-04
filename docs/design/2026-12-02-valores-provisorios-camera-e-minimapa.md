# Valores provisórios da câmera e do minimapa

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas.** Valores de interface da tarefa 1.5 (#30), escolhidos para a primeira versão da câmera e do minimapa. Nenhum é número de balanceamento nem texto de jogo; todos ficam em constantes marcadas `PROVISÓRIO` no código do cliente (`client/Main.cs` e `client/Minimap.cs`).

> **Substituídos pela #234 (2026-12-04):** o minimapa quadrado de 1 px por tile no alto à direita deu lugar ao minimapa redondo e detalhado no canto inferior direito. `Minimap.PixelsPerTile`, `Minimap.Margin`, `Minimap.MarkerSize` e `Minimap.BorderColor` saíram; as cores livre, bloqueado e saída continuam como fundo e destaque da imagem detalhada. Os valores novos estão em [valores provisórios do minimapa redondo](2026-12-04-valores-provisorios-minimapa-redondo.md). A linha da câmera e a da resolução base continuam valendo.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Velocidade de suavização da câmera (`PositionSmoothingSpeed`) | 8 | `Main.CameraSmoothingSpeed` | Acompanha o passo de um tile sem deixar o jogador perto da borda da tela; o padrão do Godot (5) atrasa demais |
| Pixels de minimapa por tile | 1 (160×160 px numa zona de 160×160) | `Minimap.PixelsPerTile` | Escala inteira, cabe no canto da resolução padrão sem cobrir o jogo |
| Margem do minimapa até a borda da janela | 8 px | `Minimap.Margin` | Só para não colar na borda |
| Cor do tile livre | verde escuro `#3a5a2a` | `Minimap.FreeColor` | Lembra o campo dos Campos de Tharn |
| Cor do tile bloqueado | cinza escuro `#2a2a2a` | `Minimap.BlockedColor` | Contraste com o livre |
| Cor das saídas | amarelo `#e0c040` | `Minimap.ExitColor` | Destaque pedido na issue |
| Marcador do jogador | quadrado 3×3 px na cor do próprio boneco, com contorno claro de 1 px | `Minimap.MarkerSize`, `MarkerColor`, `MarkerOutlineColor` | Mesma identidade visual do boneco provisório |
| Contorno do minimapa | 1 px preto translúcido (60%) | `Minimap.BorderColor` | Separar do mundo |
| Resolução base | **decidida em 2026-12-03** (#220): 960×540, tela cheia ao abrir, escala inteira e aspecto `expand` (ver [resolução e tela cheia](../tecnico/2026-12-03-resolucao-e-tela-cheia.md)); antes, a padrão do Godot | `client/project.godot` | Deixou de ser provisória |

Desde a #142, as cores livre e bloqueado passaram a ser só a cor de reserva: o terreno do minimapa usa a cor média do tile visível mais de cima, com os bloqueados escurecidos (ver [valores provisórios do terreno no cliente](2026-12-03-valores-provisorios-terreno-no-cliente.md)).

## O que fica de fora

- Zoom da câmera.
- Membros do grupo (marco 7), outros jogadores e PK (depois do nível 30) no minimapa.

Os NPCs, os marcadores de missão e os pontos `local` no minimapa entraram com a tarefa 6.4; os valores deles estão em `docs/design/2026-12-02-valores-provisorios-interface-de-missoes.md`.
