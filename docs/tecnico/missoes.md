# Missões

Data: 2026-12-02

Status: regras da tarefa 6.2 (issue #65). Os cinco tipos de objetivo (falar, derrotar, coletar, ir até, chefe) são **decididos** em `docs/design/2026-12-01-regiao-campos-de-tharn.md`. Aplica os itens 7 (banco fora do ciclo) e 9 (data-driven) do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decididos**. Os números e textos provisórios estão em `docs/design/2026-12-02-valores-provisorios-missoes.md`.

Recompensas (6.3), interface de missões no cliente (6.4), quadro de avisos (6.5) e progresso em grupo (7.2) ficam fora.

## Onde fica cada coisa

- **Dados**: `data/quests.json` (formato e recusas em `docs/tecnico/formato-de-dados.md`); o campo opcional `boss` de `data/monsters.json`; as ações `aceitar_missao` e `entregar_missao` com o `questId` nas escolhas de `data/dialogs.json`; os pontos `local` e `coleta` do `.tmj` (`docs/tecnico/formato-de-zona.md`).
- **Regras puras** (biblioteca compartilhada, sem relógio, rede nem banco): `src/Valdren.Shared/Quests/`. `QuestLog` guarda as missões ativas (id → progresso por objetivo, na ordem de `objectives`) e o conjunto das concluídas; `QuestRules` tem aceitar e entregar (ordem das recusas), a visibilidade das escolhas, o marcador do NPC, o avanço dos objetivos, o progresso de `coletar` pelo inventário, a normalização do progresso carregado e o limite `MaxActive` (20, **provisório**). `DialogRules.VisibleChoices` recebe o contexto das missões (`QuestChoiceContext`).
- **Zona**: `src/Valdren.Server/World/Zone.Quests.cs` aplica as regras: aceitar, entregar, abandonar, falar, ir até, abate e queda, coleta e marcadores. Tudo na thread do ciclo.
- **Passo do ciclo**: o `GameStep` manda o `ActiveQuests` na entrada, repassa o `AbandonQuest` ao `GameWorld` (que entrega à zona da sessão, como o `SelectTarget`) e salva quem aceitou, entregou ou abandonou.
- **Banco**: tabelas `CharacterQuests` e `CharacterCompletedQuests` (migração `AddCharacterQuests`, ver `docs/tecnico/banco.md`).

## Estado das missões de um personagem

- Uma instância de `QuestLog` por personagem em jogo. A mesma instância fica no `OnlineCharacter` e na entidade da zona (`PlayerCombatant.Quests`, comparado por referência como o `Vitals`) e vai junto na troca de zona e no renascimento. A zona também recebe a mesma instância do `Inventory` (`PlayerCombatant.Inventory`) para dar e tirar itens de missão. Jogador sem `QuestLog` na zona (só testes) não tem nada de missão: nenhuma escolha de missão aparece, nenhum marcador sai e as ações são ignoradas.
- Uma missão `repetivel` pode estar concluída e ativa ao mesmo tempo.
- Progresso de `coletar` = `min(quantidade do item no inventário, count)`, recalculado sempre que a zona muda esse item no inventário (queda, coleta, entrega, abandono) e na carga. Os outros tipos guardam o contador (0 a `count`; `falar`, `ir_ate` e `chefe` vão de 0 a 1) e nunca diminuem. Objetivo completo não avança mais.

## Regras

### Aceitar (`aceitar_missao`, `Zone.AcceptQuest`)

A primeira regra que falha decide; a recusa manda `QuestRejected(questId, motivo)` só ao jogador e o diálogo continua aberto no mesmo nó:

1. jogador morto ou fora da zona: ignorado;
2. missão inexistente → `UnknownQuest`;
3. NPC a mais de `ZoneOptions.NpcInteractRangeTiles` (ou fora da zona) → `OutOfRange`;
4. o NPC não é o `giverNpcId` → `WrongNpc`;
5. já ativa → `AlreadyActive`;
6. concluída e não `repetivel` → `AlreadyCompleted`;
7. nível abaixo de `minLevel` → `LevelTooLow`;
8. alguma de `requiredQuests` não concluída → `MissingPrerequisite`;
9. já com 20 ativas → `TooManyActive`.

Aceito: a missão entra nas ativas com o progresso inicial (o de `coletar` vem do inventário), o jogador recebe `QuestAccepted(questId, progresso)`, o diálogo fecha (`DialogClosed`), os marcadores são recalculados e a sessão entra nos salvamentos do passo.

### Entregar (`entregar_missao`, `Zone.DeliverQuest`)

Regras 1 a 3 iguais; 4: o NPC não é o `receiverNpcId` → `WrongNpc`; 5: não está ativa → `NotActive`; 6: algum objetivo incompleto → `ObjectivesIncomplete`. Aceito: sai do inventário `count` de cada item de `coletar` da missão (`InventorySlotChanged` por espaço mudado), a missão sai das ativas e entra nas concluídas, o jogador recebe `QuestCompleted(questId)`, o diálogo fecha, os marcadores são recalculados e a sessão entra nos salvamentos. Sem recompensa (6.3).

### Escolhas visíveis

`DialogRules.VisibleChoices(nó, nível, classe, contexto)`: `aceitar_missao` aparece quando as regras 2 e 4 a 8 de aceitar passam (o limite de 20 não esconde: o jogador recebe `TooManyActive`); `entregar_missao` aparece quando as regras 2 e 4 a 6 de entregar passam. As condições `minLevel` e `classId` continuam valendo juntas. Sem contexto (personagem sem missões), escolha com `questId` não aparece.

### Abandonar (`AbandonQuest`, cliente → servidor)

Jogador fora do jogo ou morto: ignorado. Missão não ativa → `QuestRejected(questId, NotActive)`. Aceito: saem do inventário **todas** as unidades dos itens de `coletar` da missão, a missão sai das ativas (o progresso some; não entra nas concluídas), o jogador recebe `QuestAbandoned(questId)`, os marcadores são recalculados e a sessão entra nos salvamentos.

### Avanço dos objetivos

Cada mudança manda `QuestProgress(questId, índice do objetivo, valor)` só ao jogador e vale para todas as missões ativas que casam:

- `falar`: quando o `InteractWithEntity` com o NPC é aceito, antes de calcular as escolhas visíveis do `DialogShown` (assim a entrega já aparece na mesma conversa).
- `derrotar` e `chefe`: no abate de monstro de ponto, para quem recebe o abate pela regra de `docs/tecnico/progressao.md` (mais dano, vivo, na zona). Progresso em grupo é da 7.2.
- `coletar`: pela mudança do inventário feita pela zona (queda, coleta, entrega, abandono).
- `ir_ate`: depois do movimento dos jogadores em cada passo e ao chegar numa zona (entrada no mundo, troca de zona, renascimento), se o jogador vivo está a até `raio` (Chebyshev) do ponto `local`, na mesma zona. Na entrada no mundo, a conferência é feita pelo `GameStep` depois do `ActiveQuests`, para o cliente já conhecer as missões.

Progresso que completa ou desfaz um objetivo recalcula os marcadores.

### Item que cai de monstro

No abate, para quem recebe o abate, cada objetivo `coletar` **incompleto** de missão **ativa** com uma entrada em `drops` para aquele monstro sorteia a chance pelo sorteio injetável da zona (o do dano, `random` de `Zone.FromMap`; cai quando `Next(0, 100) < chancePercent`). Sucesso dá 1 unidade direto no inventário (`InventorySlotChanged` e `QuestProgress`). Inventário cheio: a unidade se perde, sem mensagem (**provisório**). Sem missão ativa ou com o objetivo completo, nada cai.

### Pegar item de coleta (`InteractWithEntity` numa entidade `Gatherable`)

1. Morto ou fora da zona: ignorado.
2. Alvo inválido (inexistente, fora da área de interesse, o próprio jogador): `DialogRejected(InvalidTarget)`, como hoje.
3. A mais de `NpcInteractRangeTiles` → `GatherRejected(entidade, OutOfRange)`.
4. Nenhuma missão ativa com objetivo `coletar` incompleto desse item → `GatherRejected(entidade, NotNeeded)`.
5. 1 unidade não cabe → `GatherRejected(entidade, InventoryFull)`; o ponto não some.

Aceito: 1 unidade no inventário, `InventorySlotChanged`, `QuestProgress`, o item some para todos (`EntityDespawned`, alvo de quem o escolheu limpo) e começa a contar o reaparecimento. Não abre nem fecha diálogo. O estado é global do ponto, não por jogador: depois de `reaparecimento` segundos o item volta ao mesmo tile como entidade nova (id novo), seguindo o padrão do reaparecimento dos monstros.

### Marcadores dos NPCs

`QuestMarker : byte` = `None = 0`, `Available = 1`, `Deliverable = 2`; `Deliverable` vence quando os dois cabem. `Available`: o NPC é `giverNpcId` de alguma missão cuja escolha de aceitar estaria visível. `Deliverable`: o NPC é `receiverNpcId` de alguma missão ativa com todos os objetivos completos.

A zona guarda por jogador o último marcador enviado de cada NPC à vista. Quando um NPC entra na vista do jogador, manda `NpcQuestMarker(npc, marcador)` logo depois do `EntitySpawned` dele, só se não for `None`. Depois de aceitar, entregar, abandonar, progresso que completa ou desfaz objetivo e subida de nível (`Zone.SetPlayerProgress`), recalcula os NPCs à vista e manda só os que mudaram (inclusive para `None`). NPC que sai da vista sai da tabela.

## Protocolo, versão 14

`Protocol.Version` subiu de 13 para 14. Nenhuma tag antiga mudou.

| Mensagem | Tag | Direção | Conteúdo |
| --- | --- | --- | --- |
| `AbandonQuest` | 17 | cliente → servidor | `QuestId` |
| `ActiveQuests` | 130 | servidor → só o jogador | `Quests`: lista de `QuestProgressState(QuestId, Progress)` em ordem ordinal de id; igualdade pelo conteúdo |
| `QuestAccepted` | 131 | servidor → só o jogador | `QuestId`, `Progress` (por objetivo); igualdade pelo conteúdo |
| `QuestProgress` | 132 | servidor → só o jogador | `QuestId`, `ObjectiveIndex`, `Value` |
| `QuestCompleted` | 133 | servidor → só o jogador | `QuestId` (entregue) |
| `QuestAbandoned` | 134 | servidor → só o jogador | `QuestId` |
| `QuestRejected` | 135 | servidor → só o jogador | `QuestId`, `Reason` (`QuestRejectReason : byte`: `Unknown = 0`, `UnknownQuest = 1`, `OutOfRange = 2`, `WrongNpc = 3`, `AlreadyActive = 4`, `AlreadyCompleted = 5`, `LevelTooLow = 6`, `MissingPrerequisite = 7`, `TooManyActive = 8`, `NotActive = 9`, `ObjectivesIncomplete = 10`) |
| `NpcQuestMarker` | 136 | servidor → só o jogador | `NpcEntityId`, `Marker` (`QuestMarker`) |
| `GatherRejected` | 137 | servidor → só o jogador | `EntityId`, `Reason` (`GatherRejectReason : byte`: `Unknown = 0`, `OutOfRange = 1`, `NotNeeded = 2`, `InventoryFull = 3`) |

`EntityKind` ganhou `Gatherable = 3`. Na entrada no mundo, a ordem passou a ser `ServerWelcome`, os `EntitySpawned` (cada NPC seguido do seu `NpcQuestMarker` quando não é `None`), `PlayerStatus`, `LearnedSkills`, `InventoryState` e **`ActiveQuests`** (sempre enviada, vazia sem missão). O cliente não mudou nesta tarefa (6.4): a `EntityKind` nova cai no `_` dos `switch` que já existem e as mensagens novas são ignoradas.

## Persistência

- Tabela `CharacterQuests` (ativas): `CharacterId` (FK para `Characters`, apaga em cascata), `QuestId` (até 64, `ValdrenDbContext.QuestIdMaxLength`), `Progress` (`integer[]`, não nulo); chave `(CharacterId, QuestId)`. Tabela `CharacterCompletedQuests`: `CharacterId` (FK, cascata), `QuestId` (até 64); chave `(CharacterId, QuestId)`. Migração `20261202190000_AddCharacterQuests`, gerada pelo `dotnet-ef` e com o id ajustado para ordenar depois da `AddCharacterSkills`.
- `CharacterSnapshot` ganhou dois parâmetros opcionais no fim, `ActiveQuests` (cópias de `QuestProgressEntry`, em ordem ordinal) e `CompletedQuests` (ids em ordem ordinal), com nulo igual a nenhuma; os dois entram na igualdade, no hash e no `ToString`. `EfCharacterRepository.SaveSnapshotAsync` troca as linhas das duas tabelas na **mesma transação** do personagem, do inventário, do equipamento e das skills.
- Carga: `ICharacterRepository.LoadQuestsAsync` devolve `SavedQuests` (ativas e concluídas, em ordem ordinal). `CharacterService.EnterAsync` descarta, com uma linha de log, missão (ativa ou concluída) que não existe em `data/quests.json`, sem recusar a entrada (mudar `data/` não tranca o personagem; a próxima gravação apaga as linhas); ativa com tamanho de progresso diferente do número de objetivos volta a zero, com log; valores fora de 0 a `count` são limitados; o progresso de `coletar` é recalculado pelo inventário (`QuestRules.Normalize`).
- Gatilhos: aceitar, entregar e abandonar **salvam** no passo em que acontecem (`Zone.QuestSaveSessions`, juntados em `GameWorld.QuestSaveSessions`, como a subida de nível); o avanço de objetivo vai nos gatilhos de sempre (`docs/tecnico/personagens.md`). O banco nunca é chamado na thread do ciclo.

## Missão de exemplo (provisória)

`data/quests.json` tem uma missão: `coelhos-dos-pastos`, "Carne para a Paliçada", `principal`, nível mínimo 1, sem pré-requisito, dada e recebida pela Capitã Mareth Ivenn, objetivo derrotar 5 `coelho-de-chifre` (Pastos do Moinho). No nó `mareth-boas-vindas` de `data/dialogs.json`, duas escolhas antes de "Até logo.": "Há trabalho nos pastos?" (`aceitar_missao`) e "Os coelhos foram abatidos." (`entregar_missao`). O texto de `mareth-pronto` mudou para não contradizer a missão. Nenhuma zona do jogo ganhou ponto `local` nem `coleta`.

## Testes

- `tests/Valdren.Tests/QuestDataLoaderTests.cs`: carga de `quests.json` e cada recusa, com a mensagem exata (categoria, nível, NPC, tipo de objetivo, campo de outro tipo, `count`, referências, item que não é de missão, chefe sem `boss`, quedas, pré-requisito inexistente, a própria missão, ciclo e item coletado em duas missões).
- `tests/Valdren.Tests/QuestRulesTests.cs`: regras puras (ordem das recusas, visibilidade, marcador, avanço, `coletar` pelo inventário, normalização, limite).
- `tests/Valdren.Tests/QuestTests.cs`: zona e `GameStep` sem rede: aceitar pelo diálogo e as recusas, cada tipo de objetivo, pré-requisito, item que cai só com a missão ativa e o objetivo incompleto, coleta com reaparecimento, abandonar tirando os itens, limite de 20, entregar, repetível, marcadores (entrada, mudanças, saída da vista), `ActiveQuests` na entrada, `AbandonQuest` pelo passo, salvamento ao aceitar e entregar, as missões na troca de zona e na cópia de salvamento.
- `tests/Valdren.Tests/Persistence/QuestPersistenceTests.cs` (Testcontainers): salvar e carregar ativas e concluídas, troca do conjunto, isolamento entre personagens, erro no meio sem gravação parcial, cascata e a entrada descartando id inválido com log.
- Ajustes: `DialogDataLoaderTests` (ações e `questId`), `DialogRulesTests` (escolha com missão), `DialogActionRegistryTests` (quatro ações), `GameDataLoaderTests` (`quests` no fim de `DefaultSpecs`, `boss`), `GameDataContentTests` (a missão real e as escolhas da Capitã), `TmjZoneReaderTests`, `WorldLoaderTests` e `ServerZoneLoadingTests` (pontos `local` e `coleta` e as falhas de carga), `MessageCodecTests` e `ProtocolTests` (versão 14, tags e enums), `MigrationTests` (tabelas, chaves e cascata), `CharacterServiceTests` (carga com missões) e `GameStepTests` (`ActiveQuests` no fim da entrada).
- As missões de teste ficam em `tests/Valdren.Tests/GameData/missoes-de-teste/` (cinco tipos, pré-requisito, `repetivel`, queda e um chefe de teste) e são somadas aos dados reais pelo `TestQuests`; nunca aparecem no jogo. O mapa de teste com `local` e `coleta` é `tests/Valdren.Tests/Zones/pontos-de-missao.tmj`.

## O que fica fora

- Recompensas de missão (experiência, itens): tarefa 6.3.
- Interface de missões no cliente (janela de oferta, rastreador, marcadores na tela): tarefa 6.4.
- Quadro de avisos: tarefa 6.5.
- Progresso de missão em grupo: tarefa 7.2.
- Item de missão no chão (queda com inventário cheio se perde).
- Pontos `local` e `coleta` nas zonas do jogo e os chefes reais (`boss`): entram com o conteúdo (8.x).
