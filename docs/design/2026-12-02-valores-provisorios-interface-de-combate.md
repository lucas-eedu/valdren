# Valores provisórios da interface de combate

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas.** Valores de interface e textos da tarefa 3.6 (#56): escolha de alvo, HUD, números de dano, animações do boneco provisório e tela de morte. Nenhum é número de balanceamento; todos ficam em constantes marcadas `PROVISÓRIO` no código do cliente (`client/Main.cs`, `client/PlaceholderAvatar.cs`, `client/CombatHud.cs`, `client/FloatingNumber.cs`, `client/DeathScreen.cs` e `client/PlayerMessages.cs`). Não vão para `data/`: não são dados de jogo lidos pelo servidor, como os de `docs/design/2026-12-02-valores-provisorios-camera-e-minimapa.md`.

Como funcionam, no código: `docs/tecnico/interface-de-combate.md`.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Alcance do Tab | 12 tiles (Chebyshev) | `Main.TabRangeTiles` | Cabe na tela padrão (meia altura de ~10 tiles mais folga) e evita escolher monstro fora da vista dentro da área de interesse (até ~47 tiles) |
| Caixa do clique | 16 px (meio tile) em volta do centro do boneco | `Main.ClickHalfSize` | O clique no tile da entidade escolhe; com o boneco andando, segue o desenho |
| Cor do coelho-de-chifre | bege `#c8b080` | `PlaceholderAvatar` (tabela por id) | Animal pequeno e passivo, distinto do chão verde |
| Cor do javali-do-campo | marrom `#7a4a2a` | `PlaceholderAvatar` (tabela por id) | Animal maior, contraste com o coelho |
| Cor do saqueador | roxo escuro `#6a3a8a` | `PlaceholderAvatar` (tabela por id) | Humano hostil; não confunde com o vermelho dos outros jogadores |
| Cor de monstro sem cor na tabela | cinza `#808080` | `PlaceholderAvatar.DefaultMonsterColor` | Monstros futuros aparecem até ganhar cor |
| Cor de NPC | verde `#40a060` | `PlaceholderAvatar.NpcColor` | Diferente de jogadores e monstros (NPCs entram na 6.x) |
| Marcador de alvo | anel branco de 2 px, raio do círculo + 4 px | `PlaceholderAvatar.TargetRingColor`, `TargetRingWidth`, `TargetRingGap` | Visível sobre qualquer cor de boneco e diferente do contorno amarelo do próprio jogador |
| Piscar ao levar dano | 0,15 s, círculo branco | `PlaceholderAvatar.FlashSeconds`, `FlashColor` | Curto, perceptível no ritmo de ataque (≥ 1 s) |
| Avanço ao atacar | 6 px na direção do alvo, 0,1 s ida e 0,1 s volta | `PlaceholderAvatar.LungeDistance`, `LungeHalfSeconds` | Pequeno o bastante para não parecer passo |
| Esmaecer de monstro morto | 0,5 s até opacidade 0 | `PlaceholderAvatar.MonsterFadeSeconds` | Dá tempo de ver o último número de dano |
| Opacidade do jogador morto | 40 % | `PlaceholderAvatar.DeadOpacity` | Continua visível, mas claramente fora de ação |
| Tempo do esmaecer do jogador morto | 0,3 s | `PlaceholderAvatar.DeadFadeSeconds` | Escolhido na implementação: transição curta, sem atrasar a tela de morte |
| Número de dano | sobe 24 px em 0,8 s e some; branco nos outros, vermelho `#ff5050` no próprio jogador | `FloatingNumber.RiseDistance`, `LifeSeconds`, `OtherColor`, `SelfColor` | Leitura rápida de quem bateu em quem |
| Contorno do número de dano | preto, 4 px | `FloatingNumber` | Escolhido na implementação: legível sobre o chão claro e sobre o boneco |
| Aviso de subida de nível | 3 s no centro da tela, na cor da barra de experiência | `CombatHud.LevelUpSeconds` | Tempo de leitura de uma frase curta |
| Cores das barras | vida `#c03030`, mana `#3050c0`, experiência `#d0b040`, fundo `#202020` | `CombatHud.HpColor`, `MpColor`, `ExperienceColor`, `BarBackgroundColor` | Convenção comum do gênero, fácil de ler |
| Tamanho das barras e margem do HUD | 220×18 px, 8 px da borda | `CombatHud.BarSize`, `CombatHud.Margin` | Escolhido na implementação: cabe o texto `Experiência a / b` e segue a margem do minimapa |
| Fundo da tela de morte | preto a 60 % | `DeathScreen.BackgroundColor` | Escolhido na implementação: o mundo continua visível por trás |
| Barra de experiência no nível 30 | cheia | `HudFractions.Experience` | No teto a experiência é 0 (`docs/tecnico/progressao.md`); barra vazia pareceria início de nível |

## Textos

| Texto | Proposta | Onde |
| --- | --- | --- |
| Botão da tela de morte | "Renascer na Vila de Tharn" | `PlayerMessages.RespawnButton` |
| Título da tela de morte | "Você morreu." | `PlayerMessages.DeathTitle` |
| Experiência perdida | "Experiência perdida: {n}." | `PlayerMessages.ExperienceLost` |
| Subida de nível | "Você alcançou o nível {n}." | `PlayerMessages.LevelReached` |
| Rótulo de monstro | "{nome} — Nv. {n}" | `PlayerMessages.NameWithLevel` |
| Quadro do alvo | nome na primeira linha e "Nível {n}" na segunda | `PlayerMessages.TargetLevel` |
| Barras do jogador | "Vida {a} / {b}", "Mana {a} / {b}", "Experiência {a} / {b}" (no 30, "Experiência máxima") e "Nível {n}" | `PlayerMessages.HpBar`, `MpBar`, `ExperienceBar`, `ExperienceMax`, `PlayerLevel` |

## O que fica de fora

- Barra de skills (tarefa 4.3), boneco em camadas (5.3) e sprites de monstros.
- Som e partículas.
