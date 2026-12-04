# Caminhada automática

Status: issue #228. O duplo clique numa missão (no painel da missão atual, que substituiu o rastreador na #234, ou no diário) faz o personagem caminhar sozinho até o objetivo atual dela; o clique no chão vazio anda até o tile. Tudo no cliente: **o servidor e o protocolo não mudam** (continua a mesma `Protocol.Version`). O personagem anda por `MoveIntent` normais, que o servidor valida como os das teclas; não há teleporte. Valores e textos provisórios em `docs/design/2026-12-04-valores-provisorios-caminhada-automatica.md`.

## O que foi decidido

- **Decidido pelo Lucas** (2026-12-03): duplo clique na missão anda até o objetivo atual, inclusive entre zonas.
- **Decidido por delegação** (2026-12-03, **a revisar**): ao chegar ao NPC, o diálogo abre sozinho; na área de monstros (e de coleta), o personagem para na borda, sem atacar nem pegar nada; clicar no chão também anda pelo mesmo A*.

## Peças

A lógica é código puro, sem Godot, em `Valdren.Shared`; o cliente só liga as peças.

| Peça | Arquivo | Papel |
| --- | --- | --- |
| A* até área | `src/Valdren.Shared/World/TilePathfinder.cs` (`FindPathToAreas`) | Caminho até o primeiro tile passável dentro de qualquer uma das áreas |
| Rota entre zonas | `src/Valdren.Shared/Navigation/ZoneRouteFinder.cs` | Menor sequência de zonas pelas saídas |
| Destino | `src/Valdren.Shared/Navigation/WalkDestination.cs` | Áreas de chegada por zona e, num NPC, o id e os tiles dele |
| Destino da missão | `src/Valdren.Shared/Quests/QuestDestinations.cs` | O destino do objetivo atual |
| Máquina da caminhada | `src/Valdren.Shared/Navigation/AutoWalker.cs` | Direção de cada passo, chegada, troca de zona, travamento e cancelamento |
| NPC da chegada | `src/Valdren.Shared/Navigation/AutoWalkArrival.cs` | Qual boneco NPC recebe o `InteractWithEntity` |
| Avisos | `src/Valdren.Shared/Navigation/AutoWalkTexts.cs` | Textos provisórios |
| Mapas de todas as zonas | `client/ZoneCatalog.cs` | Lê uma vez os `data/zones/*.tmj` embutidos (pontos e saídas) |
| Destino no mundo | `client/AutoWalkMarker.cs` | Contorno do destino, desenhado em código |
| Ligação | `client/Main.cs`, `client/Screens/QuestTracker.cs`, `client/Screens/QuestJournal.cs`, `client/Minimap.cs` | Duplo clique, clique no chão, passos, cancelamentos, chegada e marcadores |

## A* até uma área

`TilePathfinder.FindPathToAreas(grid, startX, startY, áreas, canEnter, limite)` usa as mesmas regras do `FindPath` dos monstros (o miolo do A* é compartilhado e o `FindPath` devolve o mesmo de antes): 8 direções, diagonal sem cortar quina, custos 10 e 14, ordem fixa dos vizinhos e o mesmo desempate. O caminho termina no **primeiro tile passável dentro de qualquer área**: é assim que o personagem "para na borda" da área de monstros. A heurística é o custo octil até o retângulo mais próximo (admissível). Partida já dentro de uma área dá lista vazia; lista de áreas vazia, nenhuma área com tile passável, sem caminho ou limite atingido dão `null`.

## Rota entre zonas

`ZoneRouteFinder.Find` faz uma busca em largura pelo **menor número de travessias**, com as saídas de cada zona (lidas pelo `ZoneCatalog`). Saída para uma zona que não está no catálogo é ignorada, como no servidor, que não a ativa. Empate: zonas de destino em ordem ordinal do id. Devolve as zonas da rota (começando na atual) ou `null`; com a zona atual já contendo o destino, só ela.

## Destino de cada objetivo

`QuestDestinations.For(missão, progresso, dados, zonas)`:

- todos os objetivos cumpridos: o NPC `receiverNpcId` (entregar);
- senão, o **primeiro objetivo incompleto**, na ordem do arquivo:
  - `falar`: o NPC do objetivo;
  - `derrotar` e `chefe`: todos os pontos `monstro` do monstro, cada um como `Around(x, y, raio)`;
  - `coletar`: os pontos `coleta` do item (`Around(x, y, 1)`); sem nenhum, os pontos `monstro` dos monstros das `drops`;
  - `ir_ate`: o ponto `local`, `Around(x, y, raio)`, o mesmo critério de chegada do servidor;
- NPC: cada ponto `npc` com o id, área `Around(x, y, 1)` (para ao lado dele);
- missão desconhecida ou nenhum ponto achado: `null` (aviso "Não foi possível achar o objetivo no mapa.").

O destino só lê as posições dos mapas e o progresso recebido do servidor; não calcula marcador nem visibilidade, então respeita a regra "o cliente não deduz" de `docs/tecnico/interface-de-missoes.md`.

## Máquina da caminhada (`AutoWalker`)

Pura e determinística; o relógio vem por parâmetro, em ms.

- **Início** (`Start`): com o destino em outra zona, usa a rota e põe como áreas desta zona os retângulos das saídas que levam à **próxima** zona da rota. Resultado `Started` (com a direção do primeiro passo), `AlreadyThere` (já está numa área do destino: estado de chegada), `NoRoute` ou `NoPath`.
- **Saídas que não são alvo**: o predicado `canEnter` barra os tiles de qualquer saída que não leva à próxima zona da rota, para não trocar de zona sem querer (inclusive nas quinas das diagonais). Só o destino de um clique no chão pode ficar sobre uma saída: o jogador escolheu aquele tile.
- **Limite de expansão**: a grade inteira (`Width × Height`), não o 1.024 dos monstros.
- **Passo** (`OnSelfTile`, a cada `EntityMoved` e `EntitySpawned` do próprio boneco): o `EntityMoved` sai no início do passo, já com o tile novo, então a direção do passo seguinte sai a tempo. O próximo tile do caminho dá a direção (`DirectionInput.FromAxes`); só manda quando ela muda. Fora do caminho (um passo a mais por latência), recalcula do tile atual.
- **Devolução às teclas**: `OnSelfTile`, `Tick` e `OnZoneEntered` recebem a direção atual das teclas (`MovementInput.LastSent`, que pode ser `None`). Ao terminar por chegada, travamento ou falta de caminho, a intenção devolvida é essa direção, e só se ela difere da última que a caminhada mandou. Assim, com uma tecla segurada, o servidor não segue andando na última direção da caminhada; sem tecla, sai `None`.
- **Chegada**: ao entrar na área final, estado de chegada e `MoveIntent` com a direção das teclas (`None` sem tecla segurada).
- **Troca de zona**: ao entrar na saída da rota, manda `None` e espera; o servidor troca de zona no fim do passo (fora de combate). Depois do `ZoneChange`, quando o próprio boneco aparece e a tela de carregamento some, `OnZoneEntered` recalcula a rota e o caminho na zona nova e manda a direção (o servidor zera o movimento na troca). Parado dentro da saída da rota (por exemplo, a troca foi recusada por combate), o recálculo dá um passo dentro da mesma saída para a troca valer.
- **Travamento** (`Tick`, a cada quadro): sem tile novo por mais que o prazo (o maior entre 1.000 ms e 2 × o último passo), recalcula; depois de 3 recálculos seguidos sem avanço, desiste com o aviso "Caminhada interrompida.".
- **Cancelamento** (`Stop(manual)`): para e devolve a direção das teclas a mandar, ou nada se a caminhada não estava andando ou se a última direção dela já é a das teclas. `Cancel` só para, sem mandar nada (volta ao login e queda da conexão).

## No cliente

- **Início**: o `QuestActivated` do painel da missão atual, embaixo do minimapa (duplo clique no painel; até a #234 era o rastreador do alto à direita), e do diário (`ItemActivated` da lista) monta o destino e começa, só em jogo, vivo, conectado e sem a tela de carregamento (a mesma condição de escolher alvo). Mostra "Caminhando até {destino}.". O diário pode ficar aberto.
- **Clique no chão vazio**: anda até o tile clicado, sem aviso de início; tile bloqueado ou sem caminho dá "Não há caminho até lá.". Clique em entidade continua igual (o primeiro escolhe, o segundo interage) e não mexe na caminhada. A mira de área continua com precedência.
- **Clique no minimapa** (#234): o clique sem arrasto dentro do círculo faz o mesmo que o clique no chão (para o macro de caça e anda até o tile pelo mesmo `WalkToTile`), com a mesma condição de escolher alvo. Arrastar o círculo só desloca a vista. Ver `docs/tecnico/minimapa.md`.
- **Cancelam** (com `MoveIntent` da direção das teclas, `None` sem tecla segurada, pelo `Stop`; nada é mandado com a tela de carregamento visível): mudança das teclas de movimento (a direção nova sai uma vez só); novo clique no chão (substitui; se o novo destino não tem caminho, sai a direção das teclas); `DialogShown` com a caminhada ainda andando (inclusive o aberto pela tecla F no meio do caminho); `EntityDamaged` em que o próprio jogador ataca ou é atacado; morte do próprio jogador; `ZoneChange` com o jogador morto (renascimento); ligar o macro de caça (#232); volta ao login e queda da conexão. Começar a caminhada (clique no chão, clique no minimapa ou duplo clique de missão) para o macro de caça.
- **Chegada a um NPC**: o cliente monta os candidatos com os bonecos NPC à vista, escolhe com `AutoWalkArrival.PickNpc` (o boneco no ponto `npc` ou a 1 tile dele, e o jogador a até `NpcInteraction.RangeTiles`), escolhe-o como alvo (`SelectTarget`) e manda `InteractWithEntity` pelo mesmo método da tecla F e do segundo clique (`RequestInteract`). Não abre a conversa se o diálogo já está visível. Sem o boneco à vista ou fora do alcance, só o aviso "Você chegou ao destino.". Como a caminhada já parou, o `DialogShown` da chegada não cancela nada.
- **Chegada à área de monstros, de coleta ou ao tile**: só para. Não ataca nem pega nada (atacar sozinho é o macro de caça, #232: ver `docs/tecnico/macro-de-caca.md`).
- **Marcadores**: com a caminhada ativa, o minimapa mostra o tile ou a área da etapa atual (inclusive a saída da rota) e o mundo mostra o contorno do destino quando ele está na zona atual (`AutoWalkMarker`, filho de `World`, na altura da mira de área). Os dois somem com a caminhada parada ou esperando a troca de zona.

A tecla F, o Esc, a dica "F — Falar" e o portão de resposta do diálogo (#227) continuam como estavam.

## Limites conhecidos

- Entidades não bloqueiam no servidor, então o caminho não desvia de monstros nem de outros jogadores.
- A grade usada no caminho é a da zona montada (`ZoneView`, com a colisão dos tilesets), a mesma do servidor. O catálogo de zonas só serve para pontos e saídas.
- Se o servidor recusa a troca de zona por combate, a caminhada tenta de novo pelo recálculo de travamento e desiste depois de 3 tentativas.
- O caminho pode atravessar áreas de monstros no meio do trajeto; um ataque recebido cancela a caminhada.

## Testes

- `tests/Valdren.Tests/TilePathfinderAreaTests.cs`: caminho por colisão, quina, borda, partida dentro da área, sem caminho, área bloqueada, lista vazia, limite e igualdade com o `FindPath` num destino de 1 tile.
- `tests/Valdren.Tests/ZoneRouteFinderTests.cs`: menor rota, zona desconhecida ignorada, sem rota e empate determinístico.
- `tests/Valdren.Tests/QuestDestinationsTests.cs`: destino de cada tipo de objetivo, a entrega, o primeiro incompleto e os casos sem ponto.
- `tests/Valdren.Tests/AutoWalkerTests.cs`: direção de cada passo, recálculo fora do caminho, borda da área, chegada com `None`, travessia de zona, saída que não é alvo barrada, clique sobre saída, cancelamento, travamento e devolução da direção das teclas (no `Stop`, na chegada e ao desistir, sem repetir a intenção já mandada). Traz uma simulação simples do passo do servidor (`AutoWalkSimulation`).
- `tests/Valdren.Tests/AutoWalkArrivalTests.cs`: NPC no tile, a 1 tile, ausente e jogador fora do alcance.
- `tests/Valdren.Tests/AutoWalkContentTests.cs`: com os mapas de `data/zones/` e as missões de `data/quests.json`, há rota da Vila de Tharn para cada zona, cada objetivo (e cada entrega) tem destino e o personagem chega a ele andando da entrada da Vila, com a simulação.
- O cliente (cliques, marcadores, diálogo na chegada) não tem teste automático: o Godot não roda na esteira; o roteiro manual vai no PR.
