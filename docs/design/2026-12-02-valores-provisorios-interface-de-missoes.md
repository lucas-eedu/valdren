# Valores provisórios da interface de missões

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas.** Valores e textos de interface da tarefa 6.4 (issue #67). Nenhum é número de balanceamento; ficam em constantes marcadas `PROVISÓRIO` no código do cliente (`client/Main.cs`, `client/EntityAvatar.cs`, `client/Minimap.cs`, `client/Screens/`) e em `src/Valdren.Shared/Quests/QuestTexts.cs`. Nenhum arquivo de `data/` mudou. Como a interface funciona está em `docs/tecnico/interface-de-missoes.md`.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Tecla de conversar | F (tecla física); o comportamento mudou na #227 (ver `docs/design/2026-12-04-valores-provisorios-dialogo-pelo-teclado.md`) | `Main._UnhandledInput` | Pedida na issue |
| Tecla do diário | L (tecla física) | `Main._UnhandledInput` | Pedida na issue |
| Abrir conversa pelo clique | só o segundo clique no NPC já escolhido | `Main.HandleWorldClick` | Pedido na issue; o primeiro clique só escolhe o alvo, como em monstros |
| Teclas numéricas no diálogo | 1 a 9, com precedência sobre a barra de skills enquanto a janela está visível | `Main.DialogChoiceKeys`, `DialogWindow.MaxNumberedChoice` | A barra usa 1 a 5; com a conversa aberta o jogador está escolhendo, e usar skill por engano seria pior |
| Escolhas numeradas | "1. texto", "2. texto"... | `DialogWindow.ShowDialog` | Mostra qual tecla usar |
| Posição do rastreador | Substituído pela #234: o rastreador virou o painel da missão atual, embaixo do círculo do minimapa, no canto inferior direito (x 792..952, y 472..532 em 960×540), visível mesmo com o minimapa desligado. Ver [valores provisórios do minimapa redondo](2026-12-04-valores-provisorios-minimapa-redondo.md) | `MinimapLayout.QuestPanel`, `Minimap.AnchorToBottomRight` | — |
| Largura do rastreador | Substituído pela #234: painel da missão atual de 160 × 60 px | `MinimapLayout.ColumnWidth`, `QuestPanelHeight` | — |
| Nome da missão no rastreador | No painel da missão atual (#234): amarelo `#f0d040`, tamanho 14, 1 linha com reticências | `QuestTracker.TitleColor`, `TitleFontSize` | Mesma cor dos marcadores; separa o nome do próximo passo |
| Linhas de objetivo no rastreador | No painel da missão atual (#234): só o próximo passo (`QuestTexts.NextStep`), tamanho 12, até 2 linhas | `QuestTracker.LineFontSize`, `StepMaxLines` | Cabe embaixo do círculo; os outros objetivos ficam no diário |
| Diário | centro da tela, 520×360 px | `client/Screens/QuestJournal.tscn` | Igual em espírito às janelas de itens |
| Abandonar | pede confirmação (`ConfirmationDialog`, botões "Confirmar" e "Cancelar") | `QuestJournal` | Abandonar apaga o progresso e tira itens (regra da 6.2) |
| Marcador acima do NPC | "!" disponível, "?" pronta para entregar, amarelo `#f0d040`, fonte padrão em tamanho 20, acima do nome | `EntityAvatar.QuestMarkerColor`, `QuestMarkerFontSize` | Pedido na issue; texto evita arte em arquivo |
| NPC no minimapa | ponto 3×3 px na cor do NPC (`#40a060`) com contorno escuro | `Minimap.NpcDotSize`, `NpcColor`, `NpcOutlineColor` | Mesma identidade do boneco provisório; distingue das saídas amarelas |
| Marcador no minimapa | "!" ou "?" em branco `#ffffff`, fonte padrão em tamanho 10, logo acima do ponto do NPC | `Minimap.QuestMarkerColor`, `QuestMarkerFontSize` | Contrasta com o amarelo das saídas |
| Ponto `local` no minimapa | quadrado vazado ciano `#40c0e0`, lado `2·raio+1` px (mínimo 3) | `Minimap.LocalColor`, `MinLocalSize` | Mostra a área de chegada; cor que não existe no minimapa |
| Quais `local` aparecem | só de objetivos `ir_ate` incompletos de missões ativas, só da zona atual | `ClientQuestState.ActiveGoToLocalIds`, `QuestMapPoints` | O objetivo cumprido não precisa mais de guia; a seta até outra zona fica fora |
| Cor do item de coleta | azul claro `#80c0f0` | `EntityAvatar.GatherableColor` | Antes ele herdava a cor de outro jogador |
| Tempo dos avisos | o de hoje (igual ao da subida de nível) | `Main.NoticeSeconds` | Sem valor novo |

## Textos

Todos em `QuestTexts`, tom sóbrio do mundo.

| Situação | Texto |
| --- | --- |
| Objetivo `falar` | "Falar com <NPC>" (completo: "Falar com <NPC> (feito)") |
| Objetivo `derrotar` | "Derrotar <monstro>: <n>/<count>" |
| Objetivo `coletar` | "Obter <item>: <n>/<count>" |
| Objetivo `ir_ate` | "Chegar ao lugar marcado no mapa" (completo: "... (feito)"); os pontos `local` não têm nome em `data/` |
| Objetivo `chefe` | "Derrotar <chefe>" (completo: "... (feito)") |
| Todos completos | "Pronta: fale com <NPC que recebe>." |
| Aceite | "Missão aceita: <missão>." |
| Objetivo completo | "<missão>: objetivo cumprido." |
| Concluída | "Missão concluída: <missão>." |
| Recompensa | "Missão concluída: <missão>. Recompensa: <xp> de experiência, <qtd>× <item>." (só as partes que existem) |
| Abandono | "Missão abandonada: <missão>." |
| Confirmação de abandono | "Abandonar <missão>? Os itens desta missão saem do inventário." |
| Diário vazio | "Nenhuma missão ativa." |
| Título do diário | "Diário de missões" |
| Categorias | "Principal", "Secundária", "Repetível" |
| F sem NPC no alvo | Substituído pela #227: F conversa com o NPC mais próximo ao alcance e, sem NPC por perto, não faz nada nem mostra aviso. Ver `docs/design/2026-12-04-valores-provisorios-dialogo-pelo-teclado.md` |
| `QuestRejected` | `OutOfRange`: "Chegue mais perto."; `WrongNpc`: "Este não é o NPC desta missão."; `AlreadyActive`: "Esta missão já está ativa."; `AlreadyCompleted`: "Você já concluiu esta missão."; `LevelTooLow`: "Seu nível ainda não basta para esta missão."; `MissingPrerequisite`: "Conclua as missões anteriores primeiro."; `TooManyActive`: "Você já tem missões demais. Abandone uma no diário (L)."; `NotActive`: "Esta missão não está ativa."; `ObjectivesIncomplete`: "Os objetivos ainda não foram cumpridos."; `InventoryFull`: "Inventário cheio: libere espaço para a recompensa."; `UnknownQuest` e o resto: "Não foi possível concluir o pedido da missão." |
| `GatherRejected` | `OutOfRange`: "Chegue mais perto para pegar."; `NotNeeded`: "Você não precisa disto agora."; `InventoryFull`: "Inventário cheio."; `NotYours` (desde a #231): "Este item não é seu."; o resto: "Não foi possível pegar." |

Missão, NPC, monstro ou item que o cliente não conhece aparece pelo próprio id. O valor do progresso é mostrado entre 0 e a quantidade pedida.
