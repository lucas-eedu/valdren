# Interface de missões no cliente

Status: tarefa 6.4 (issue #67), fecha o marco 6 no cliente. Usa as regras de missão da 6.2 e as recompensas da 6.3 (`docs/tecnico/missoes.md`) e parte da janela de diálogo da 4.3 (`docs/tecnico/npcs-e-dialogos.md`). O servidor e o protocolo **não mudam** (continua a versão 15): tudo o que o cliente usa já era enviado. Teclas, cores, tamanhos e textos são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-interface-de-missoes.md`.

## Regra principal: o cliente não deduz

O cliente só mostra o que o servidor mandou. Os marcadores "!" (missão disponível) e "?" (pronta para entregar) vêm só do último `NpcQuestMarker` recebido para aquela entidade; nenhum código do cliente calcula marcador ou visibilidade a partir de `data/quests.json` ou das regras do servidor. Os dados de `data/` são usados só para nomes e textos (nome da missão, categoria, `offerText`, nomes de NPC, monstro e item, quantidade pedida de cada objetivo).

O destino da caminhada automática (#228, `QuestDestinations`, ver `docs/tecnico/caminhada-automatica.md`) também respeita esta regra: ele só lê as posições dos pontos dos mapas (`npc`, `monstro`, `coleta`, `local`) e o progresso recebido do servidor para escolher o primeiro objetivo incompleto; não calcula marcador nem visibilidade.

## Estado (`ClientQuestState`, Shared)

`src/Valdren.Shared/Quests/ClientQuestState.cs`, classe pura sem Godot:

- `ActiveQuests` substitui todas as missões, na ordem recebida; `QuestAccepted` adiciona no fim (ou substitui o progresso no lugar, se já estava ativa); `QuestProgress` troca o valor do objetivo (missão desconhecida ou índice fora da lista é ignorado, sem exceção); `QuestCompleted` e `QuestAbandoned` removem.
- Marcadores por id de entidade de NPC: `NpcQuestMarker` grava (com `None` remove); `ForgetEntity(id)` remove; `ClearMarkers()` limpa todos; `Clear()` limpa missões e marcadores.
- `ActiveGoToLocalIds(GameData)`: ids de `local` dos objetivos `ir_ate` ainda incompletos das missões ativas, sem repetição.
- `CompletesObjective(QuestProgress, GameData)`: se a mensagem, aplicada agora, leva o objetivo à quantidade pedida (para o aviso de objetivo cumprido). `AllObjectivesDone(QuestData, progresso)`: se todos os objetivos estão na quantidade pedida (para a linha "pronta para entregar"). As duas só comparam o progresso recebido com o `count` do objetivo.

`QuestTexts` (mesma pasta) monta as linhas e os avisos; `QuestMapPoints.LocalsToShow` escolhe, dos pontos da zona, os `local` cujo id está em `ActiveGoToLocalIds`.

## Teclas e cliques

- **Primeiro clique** esquerdo numa entidade que não é o alvo: só a escolhe como alvo (mudou na 6.4: antes o clique num NPC já abria a conversa).
- **Segundo clique** no alvo atual, se for NPC (`EntityKind.Npc`) ou item de coleta (`EntityKind.Gatherable`): manda `InteractWithEntity`.
- **F** (tecla física; mudou na #227), em jogo, vivo, sem tela de carregamento e sem digitar no chat (com o chat em foco, F digita a letra). A decisão é pura, em `InteractKey.Resolve` (`src/Valdren.Shared/Dialogs/`):
  - com a janela de diálogo visível: escolhe a **primeira opção visível** (índice 0), pelo mesmo caminho do clique; sem escolha ou esperando a resposta da escolha anterior, não faz nada. Nunca abre outra conversa. Regra **decidida por delegação (2026-12-03, #227), a revisar**; as outras opções ficam no mouse e nas teclas 1 a 9;
  - sem diálogo: com NPC ou item de coleta no alvo e ao alcance, manda `InteractWithEntity(alvo)`; senão, com um NPC ao alcance, manda `InteractWithEntity` do **NPC mais próximo** (`NpcInteraction.Nearest`: Chebyshev, depois distância euclidiana ao quadrado, depois menor id, como o Tab); sem NPC por perto, **não faz nada e não mostra aviso** (o antigo "Selecione um NPC." saiu).
  - O alcance é `NpcInteraction.RangeTiles` (3 tiles, Chebyshev), a mesma constante do padrão do servidor (`ZoneOptions.DefaultNpcInteractRangeTiles`). O servidor continua conferindo a distância e responde `DialogRejected(OutOfRange)` ou `GatherRejected(OutOfRange)`, que viram aviso.
- **Dica "F — Falar"**: um `Label` no centro inferior, uma linha (24 px) acima da linha de avisos, sem pegar clique. Aparece só em jogo, vivo, sem carregamento, sem digitar no chat, com o diálogo escondido e um NPC ao alcance; é atualizada a cada quadro.
- **1 a 9** com a janela de diálogo visível: escolhem a opção de mesmo número e têm precedência sobre a barra de skills (sem a opção daquele número, a tecla não faz nada e não usa skill). Com a janela escondida, 1 a 5 continuam na barra.
- **Uma escolha por vez**: toda escolha (F, número ou clique) passa pelo `DialogReplyGate`; depois de mandar `ChooseDialogOption`, as próximas esperam a resposta (`DialogShown`, `DialogClosed`, `DialogRejected`, `QuestAccepted`, `QuestCompleted`, `QuestRejected`, `SkillLearned` ou `SkillLearnRejected`) ou o prazo de 1000 ms, para duas teclas rápidas não pularem uma fala. Troca de zona, morte, volta ao login e Esc também liberam.
- **L** (tecla física): abre e fecha o diário.
- **Duplo clique numa missão** (#228), no painel da missão atual (era o rastreador até a #234) ou no diário: o personagem caminha sozinho até o objetivo atual dela (NPC, área de monstros, coleta ou `local`), inclusive atravessando zonas; ao chegar ao NPC, a conversa abre pelo mesmo `InteractWithEntity` da tecla F. Ver `docs/tecnico/caminhada-automatica.md`.
- **Clique no chão vazio** (#228): caminha até o tile pelo mesmo A*. Clique em entidade continua como antes (o primeiro escolhe, o segundo interage) e não mexe na caminhada; com a mira de área ligada, o clique continua lançando a skill. Tecla de movimento, novo clique no chão, diálogo aberto (inclusive pela tecla F), dano dado ou recebido e morte cancelam a caminhada.
- **Esc**, em ordem (mudou na #227): com o diálogo visível, **só** o esconde (no cliente, sem mandar escolha e sem fechar ou abrir outra janela); senão sai da mira; senão fecha o diário; senão fecha as janelas de itens; senão limpa o alvo. Quando chega um `DialogShown` com a mira de área ligada, a mira sai, para Esc e F não disputarem.
- **Ordem das escolhas** (`data/dialogs.json`, #227): para a primeira opção ser sempre aceitar, entregar ou continuar, em todo nó as escolhas de missão vêm antes das outras, nos nós de conversa "Até logo." vem antes de "Voltar." (o F repetido termina a conversa) e a escolha de fechar continua a última do nó inicial. Ver `docs/design/2026-12-04-valores-provisorios-dialogo-pelo-teclado.md`.

## Janelas

Todas são cenas `.tscn` em `client/Screens/` com controles nativos do Godot; nenhuma conhece a rede (avisam a cena principal por eventos).

- **Diálogo** (`DialogWindow`): nome do NPC, fala, um botão por escolha, numerado ("1. texto"), e um rodapé criado em código com as teclas ("F: primeira opção · 1–9: escolher · Esc: sair"). `TryChooseByNumber(n)` escolhe pelo número e `TryChooseFirst()` pela tecla F; o evento `ChoiceSelected` continua com o índice da lista do `DialogShown`.
- **Rastreador → painel da missão atual** (`QuestTracker`, `PanelContainer` de 160 × 60 com dois `Label`s; #234): no canto inferior direito, logo abaixo do círculo do minimapa (x 792..952, y 472..532 em 960×540, pelo `MinimapLayout.QuestPanel`). Mostra só a **missão atual** (`ClientQuestState.Current`, a primeira ativa na ordem recebida): o nome em amarelo, numa linha com reticências, e o próximo passo (`QuestTexts.NextStep`: a linha do primeiro objetivo incompleto, ou "Pronta: fale com <NPC>."), até 2 linhas. As outras missões ativas ficam no diário (L). Sem missão ativa, escondido; com o minimapa desligado pela tecla M, continua visível. O conteúdo (`VBoxContainer`, `MouseFilter.Stop`) pega o duplo clique e dispara o evento `QuestActivated(questId)`; o painel e os rótulos continuam com `MouseFilter.Ignore`. Fica na camada do minimapa. Até a #233, o rastreador ficava no alto à direita, abaixo do minimapa, com todas as missões ativas e uma linha por objetivo.
- **Diário** (`QuestJournal`, na camada das janelas): `ItemList` com as ativas; a selecionada mostra nome, categoria, o `offerText` como descrição, os objetivos com o progresso e o botão Abandonar. Abandonar abre um `ConfirmationDialog`; confirmado, a cena principal manda `AbandonQuest(questId)`. A lista só muda com o `QuestAbandoned`. Sem missão, "Nenhuma missão ativa.". Desde a #228, o `ItemActivated` da lista (duplo clique) dispara o evento `QuestActivated(questId)`, com o id lido do metadado do item; o diário pode ficar aberto durante a caminhada.

Painel da missão atual e diário são refeitos a cada mudança do `ClientQuestState`.

## Marcadores e minimapa

- **Acima do NPC** (`EntityAvatar.SetQuestMarker`): um `Label` com "!" ou "?" acima do nome, escondido com `None`. A cena principal chama ao receber `NpcQuestMarker` (se o boneco já existe) e ao criar o boneco de um NPC que já tem marcador guardado.
- **Minimapa** (`Minimap`, redondo no canto inferior direito desde a #234; ver `docs/tecnico/minimapa.md`): além do terreno, das saídas e da seta do jogador, desenha os NPCs da zona (pontos `npc` do mapa, posição fixa), os "!" e "?" dos NPCs com marcador recebido (na posição do boneco do NPC) e os pontos `local` da zona atual escolhidos por `QuestMapPoints`, como quadrado vazado do tamanho do `raio` (vezes o zoom). NPCs, marcadores e grupo só aparecem dentro do círculo. Tudo desenhado em código, com a fonte padrão do tema; nenhuma arte nova.
- **Objetivo da missão atual** (#234): losango amarelo `#f0d040` no centro da área mais próxima do objetivo atual da missão atual (`QuestDestinations` e `MinimapGeometry.NearestAreaCenter`), só com área na zona atual; fora do círculo, fica preso à borda.
- **Destino da caminhada automática** (#228): enquanto ela está ativa, o minimapa desenha o tile (ponto de 3 px) ou a área (quadrado vazado) da etapa atual na zona atual, e o mundo desenha o contorno do destino quando ele está na zona atual (`AutoWalkMarker`), na cor provisória `#40e0a0`.
- **Item de coleta**: o boneco tem cor própria (antes herdava a de outro jogador). Nenhuma zona do jogo tem coleta hoje.

## Avisos

Na linha de avisos acima da barra: `QuestAccepted` ("Missão aceita: ..."), `QuestCompleted` ("Missão concluída: ..."), `QuestRewarded` (substitui o de concluída pelo texto combinado com a experiência e os itens, porque chega logo depois no mesmo passo), `QuestAbandoned`, `QuestRejected` e `GatherRejected` (texto por motivo) e o objetivo cumprido ("<missão>: objetivo cumprido.", quando um `QuestProgress` leva o objetivo à quantidade pedida). O `QuestRewarded` não mexe na barra de experiência: o `PlayerStatus` seguinte faz isso.

## Limpeza

- `ZoneChange`: limpa os marcadores (eram dos NPCs da zona antiga); as missões ficam, porque o servidor não reenvia `ActiveQuests` na troca.
- `EntityDespawned`: esquece o marcador daquela entidade (o servidor manda outro quando o NPC volta à vista).
- Volta ao login: limpa missões e marcadores e esconde o painel da missão atual e o diário.
- Morte do próprio jogador: fecha o diálogo (como antes) e o diário, e libera o portão de resposta.

## Testes

- `tests/Valdren.Tests/ClientQuestStateTests.cs`: cada mensagem, missão desconhecida e índice fora da lista ignorados, ordem de chegada, marcadores (gravar, `None`, esquecer, limpar), `ActiveGoToLocalIds`, `CompletesObjective`, `AllObjectivesDone` e a missão atual (`Current`, #234).
- `tests/Valdren.Tests/QuestTextsTests.cs`: texto não vazio para cada `QuestRejectReason` e `GatherRejectReason`, as linhas dos cinco tipos com nomes de `data/` e o id como reserva, o valor limitado ao `count`, os textos provisórios e o próximo passo (`NextStep`, #234).
- `tests/Valdren.Tests/QuestMapPointsTests.cs`: só os `local` com id ativo, na ordem da zona.
- `tests/Valdren.Tests/InteractKeyTests.cs`, `NpcInteractionTests.cs`, `DialogReplyGateTests.cs` e `DialogKeyOrderContentTests.cs` (#227): cada ramo da tecla F, o NPC mais próximo e o alcance igual ao do servidor, o portão de resposta com o prazo e a ordem das escolhas no `data/dialogs.json` real.
- `TilePathfinderAreaTests.cs`, `ZoneRouteFinderTests.cs`, `QuestDestinationsTests.cs`, `AutoWalkerTests.cs`, `AutoWalkArrivalTests.cs` e `AutoWalkContentTests.cs` (#228): o A* até área, a rota entre zonas, o destino por tipo de objetivo, a máquina da caminhada (com travessia de zona), o NPC da chegada e as rotas e destinos com os mapas e as missões reais.
- As janelas e o desenho não têm teste automático (o Godot não roda na esteira); o roteiro manual vai no PR.

## O que fica fora

- Esc esconde o diálogo só no cliente. Avisar o servidor exigiria uma mensagem nova (protocolo 16) e não muda o jogo: o servidor fecha o diálogo quando o jogador se afasta, um novo `InteractWithEntity` substitui o aberto e, com a janela escondida, o cliente não manda `ChooseDialogOption`. Fica como sugestão técnica para depois.
- Dois jogadores pegando a mesma coleta no mesmo passo: regra do servidor, fora desta tarefa de cliente.
- Mostrar `offerText`, `progressText` e `completionText` dentro da janela de diálogo: o `DialogShown` não diz qual missão a conversa oferece, e mostrar exigiria mudar o protocolo. O `offerText` aparece no diário.
- Retratos, som, voz e seta de navegação até um `local` de outra zona (a caminhada automática da #228 anda até lá, mas o minimapa só mostra o destino da zona atual); marcadores de NPC fora da área de interesse (o servidor só envia marcador de NPC à vista).
