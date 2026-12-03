# Missões

Data: 2026-12-02

Status: regras da tarefa 6.2 (issue #65), recompensas da tarefa 6.3 (issue #66) e quadro de avisos da tarefa 6.5 (issue #68). Os cinco tipos de objetivo (falar, derrotar, coletar, ir até, chefe) são **decididos** em `docs/design/2026-12-01-regiao-campos-de-tharn.md`. Aplica os itens 7 (banco fora do ciclo) e 9 (data-driven) do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decididos**. Os números e textos provisórios estão em `docs/design/2026-12-02-valores-provisorios-missoes.md`.

A experiência vinda principalmente de missões e os sets e armas como recompensa de missão são **decididos** (`docs/design/2026-11-30-base-do-jogo.md` e seção 5 de `docs/design/2026-12-01-regiao-campos-de-tharn.md`). O quadro de avisos (6.5) está na seção própria, abaixo. O progresso em grupo (7.2) vale para `derrotar`, `chefe` e as quedas de item de missão (ver "Avanço dos objetivos" e `docs/tecnico/grupo.md`); a entrega e a recompensa continuam individuais. A interface de missões no cliente (tarefa 6.4) está em `docs/tecnico/interface-de-missoes.md`.

## Onde fica cada coisa

- **Dados**: `data/quests.json` (formato e recusas em `docs/tecnico/formato-de-dados.md`); o campo opcional `boss` de `data/monsters.json`; as ações `aceitar_missao` e `entregar_missao` com o `questId` nas escolhas de `data/dialogs.json`; os pontos `local` e `coleta` do `.tmj` (`docs/tecnico/formato-de-zona.md`).
- **Regras puras** (biblioteca compartilhada, sem relógio, rede nem banco): `src/Valdren.Shared/Quests/`. `QuestLog` guarda as missões ativas (id → progresso por objetivo, na ordem de `objectives`) e o conjunto das concluídas; `QuestRules` tem aceitar e entregar (ordem das recusas), a visibilidade das escolhas, o marcador do NPC, o avanço dos objetivos, o progresso de `coletar` pelo inventário, a normalização do progresso carregado e o limite `MaxActive` (20, **provisório**). `DialogRules.VisibleChoices` recebe o contexto das missões (`QuestChoiceContext`).
- **Zona**: `src/Valdren.Server/World/Zone.Quests.cs` aplica as regras: aceitar, entregar, abandonar, falar, ir até, abate e queda, coleta e marcadores. Tudo na thread do ciclo.
- **Passo do ciclo**: o `GameStep` manda o `ActiveQuests` na entrada, repassa o `AbandonQuest` ao `GameWorld` (que entrega à zona da sessão, como o `SelectTarget`), aplica a experiência das recompensas logo depois de cada `ChooseDialogOption` e salva quem aceitou, entregou ou abandonou.
- **Banco**: tabelas `CharacterQuests` e `CharacterCompletedQuests` (migração `AddCharacterQuests`, ver `docs/tecnico/banco.md`).

## Estado das missões de um personagem

- Uma instância de `QuestLog` por personagem em jogo. A mesma instância fica no `OnlineCharacter` e na entidade da zona (`PlayerCombatant.Quests`, comparado por referência como o `Vitals`) e vai junto na troca de zona e no renascimento. A zona também recebe a mesma instância do `Inventory` (`PlayerCombatant.Inventory`) para dar e tirar itens de missão. Jogador sem `QuestLog` na zona (só testes) não tem nada de missão: nenhuma escolha de missão aparece, nenhum marcador sai e as ações são ignoradas.
- Uma missão `repetivel` pode estar concluída e ativa ao mesmo tempo (regra de repetição **provisória** na seção "Quadro de avisos (6.5)").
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

Regras 1 a 3 iguais; 4: o NPC não é o `receiverNpcId` → `WrongNpc`; 5: não está ativa → `NotActive`; 6: algum objetivo incompleto → `ObjectivesIncomplete`; 7: o inventário não comporta o resultado final → `InventoryFull` (ver Recompensas). Aceito: sai do inventário `count` de cada item de `coletar` da missão e entram os itens de recompensa (`InventorySlotChanged` por espaço mudado), a missão sai das ativas e entra nas concluídas, o jogador recebe `QuestCompleted(questId)`, o diálogo fecha, os marcadores são recalculados, a sessão entra nos salvamentos e a recompensa fica pendente para o passo do ciclo.

### Recompensas (6.3)

A recompensa vem do campo opcional `rewards` de `data/quests.json` (`experience` e `items`; formato em `docs/tecnico/formato-de-dados.md`). Missão sem `rewards` não dá nada (`QuestData.RewardsOrNone`).

- **Tudo ou nada (regra 7 da entrega).** Depois das regras 1 a 6 (sem mudar a ordem nem a visibilidade), `QuestRules.DeliveryExchange` monta as retiradas (`count` de cada item de `coletar`) e as adições (`rewards.items`), e `Inventory.TryExchange` aplica as duas de uma vez (ver `docs/tecnico/inventario.md`): o espaço liberado pelos itens de missão que saem conta para caber a recompensa. Se não cabe, `QuestRejected(questId, InventoryFull)` só ao jogador, o diálogo continua aberto no mesmo nó e nada muda (inventário, missões, marcadores, salvamentos, recompensas pendentes). A escolha `entregar_missao` continua visível com o inventário cheio: o jogador recebe o motivo ao escolher, como o `TooManyActive` no aceitar.
- **Recompensa por classe (8.4a).** Cada item de `rewards.items` pode ter `classId` (opcional). Na entrega só entram os itens sem `classId` e os com `classId` igual (ordinal) à classe do personagem, na ordem do arquivo (`QuestRules.RewardItemsFor(quest, classId)`, usado por `QuestRules.DeliveryExchange(quest, classId)` com o `ClassId` do jogador); personagem sem classe recebe só os sem `classId`. A regra 7 confere só o que de fato entraria, e a `QuestReward` pendente (e o `QuestRewarded`) lista só esses itens. Nenhuma mensagem nova, nenhuma migração: o protocolo não muda.
- **Itens.** Entram no inventário pela troca atômica, com as regras do `TryAdd` (pilhas existentes primeiro, depois espaços vazios na ordem). Equipamento é item: vai para o inventário e não é equipado sozinho. Depois da troca, os objetivos `coletar` das **outras** missões ativas são recontados pelos itens que saíram (a missão entregue já saiu das ativas).
- **Experiência.** A zona guarda a recompensa pendente (`QuestReward(SessionId, QuestId, Experience, Items)`), e o `GameStep`, logo depois de tratar cada `ChooseDialogOption`, a drena (`GameWorld.TakeQuestRewards`) e soma a experiência por `ExperienceRules.ApplyGain` **sem redução por nível** (a redução da 3.5 é só do abate). Pode subir vários níveis: o mesmo método do abate (`ApplyGainedExperience`) recalcula os atributos com os bônus do equipamento, enche vida e mana com as máximas novas e manda `EntityLevelUp` a quem vê. No nível 30 (ou com a curva vazia) a experiência é ignorada e os itens vêm mesmo assim. Não sai `ExperienceGained` (ele identifica o monstro de origem); o `PlayerStatus` do fim do passo atualiza a barra. Drenar logo depois do comando garante que uma desconexão no mesmo passo salve a cópia já com a experiência.
- **Aviso.** O jogador recebe `QuestRewarded(questId, experiência efetivamente ganha, itens)`: 0 de experiência no teto.
- **Ordem das mensagens na entrega aceita:** `InventorySlotChanged` (espaços mudados), `QuestProgress` de recontagem quando houver, `QuestCompleted`, `DialogClosed`, os `NpcQuestMarker` que mudaram; em seguida, no mesmo passo, `QuestRewarded` e, se subiu, `EntityLevelUp` (e os marcadores que mudam com o nível); `PlayerStatus` no fim do passo.

### Escolhas visíveis

`DialogRules.VisibleChoices(nó, nível, classe, contexto)`: `aceitar_missao` aparece quando as regras 2 e 4 a 8 de aceitar passam (o limite de 20 não esconde: o jogador recebe `TooManyActive`); `entregar_missao` aparece quando as regras 2 e 4 a 6 de entregar passam. As condições `minLevel` e `classId` continuam valendo juntas. Sem contexto (personagem sem missões), escolha com `questId` não aparece.

### Abandonar (`AbandonQuest`, cliente → servidor)

Jogador fora do jogo ou morto: ignorado. Missão não ativa → `QuestRejected(questId, NotActive)`. Aceito: saem do inventário **todas** as unidades dos itens de `coletar` da missão, a missão sai das ativas (o progresso some; não entra nas concluídas), o jogador recebe `QuestAbandoned(questId)`, os marcadores são recalculados e a sessão entra nos salvamentos.

### Avanço dos objetivos

Cada mudança manda `QuestProgress(questId, índice do objetivo, valor)` só ao jogador e vale para todas as missões ativas que casam:

- `falar`: quando o `InteractWithEntity` com o NPC é aceito, antes de calcular as escolhas visíveis do `DialogShown` (assim a entrega já aparece na mesma conversa).
- `derrotar`: no abate de monstro de ponto, para quem recebe o abate pela regra de `docs/tecnico/progressao.md` (mais dano, vivo, na zona) e, em grupo (7.2), para cada membro **elegível** (mesma zona, vivo, a até 30 tiles do monstro; ver `docs/tecnico/grupo.md`), na ordem dos elegíveis (quem recebe primeiro), para quem tem a missão ativa. Vale para qualquer missão ativa, inclusive a repetível `javalis-nas-cercas`. Ajudante chamado por chefe nunca conta (ver `docs/tecnico/chefes.md`).
- `chefe` (tarefa 8.7, **provisório**): na morte do chefe, antes do `derrotar` e das quedas, uma vez por jogador, para a união de cada jogador da **tabela de dano** do chefe com dano > 0 ainda na zona (vivo ou morto), na ordem da tabela, e dos elegíveis do abate que não estão na tabela (o grupo de quem recebe), mesmo sem grupo entre eles e mesmo sem quem receba a experiência (mundo aberto). Regras completas em `docs/tecnico/chefes.md`. `falar`, `ir_ate`, `coletar` no chão e a entrega (com a recompensa) continuam individuais: cada um entrega a própria missão.
- `coletar`: pela mudança do inventário feita pela zona (queda, coleta, entrega, abandono).
- `ir_ate`: depois do movimento dos jogadores em cada passo e ao chegar numa zona (entrada no mundo, troca de zona, renascimento), se o jogador vivo está a até `raio` (Chebyshev) do ponto `local`, na mesma zona. Na entrada no mundo, a conferência é feita pelo `GameStep` depois do `ActiveQuests`, para o cliente já conhecer as missões.

Progresso que completa ou desfaz um objetivo recalcula os marcadores.

### Item que cai de monstro

No abate, para quem recebe o abate e, em grupo, para cada membro elegível (cada um com o próprio sorteio, na ordem dos elegíveis, logo depois do `derrotar` dele; o `chefe` de chefe vem antes, para todos da tabela de dano, mas a queda não: segue só quem recebe e os elegíveis), cada objetivo `coletar` **incompleto** de missão **ativa** com uma entrada em `drops` para aquele monstro sorteia a chance pelo sorteio injetável da zona (o do dano, `random` de `Zone.FromMap`; cai quando `Next(0, 100) < chancePercent`). Sucesso dá 1 unidade direto no inventário (`InventorySlotChanged` e `QuestProgress`). Inventário cheio: a unidade se perde, sem mensagem (**provisório**). Sem missão ativa ou com o objetivo completo, nada cai.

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

## Protocolo, versão 15

`Protocol.Version` subiu de 13 para 14 na 6.2 e de 14 para 15 na 6.3 (`QuestRewarded`, tag 138, e `QuestRejectReason.InventoryFull = 11`). Nenhuma tag antiga mudou.

| Mensagem | Tag | Direção | Conteúdo |
| --- | --- | --- | --- |
| `AbandonQuest` | 17 | cliente → servidor | `QuestId` |
| `ActiveQuests` | 130 | servidor → só o jogador | `Quests`: lista de `QuestProgressState(QuestId, Progress)` em ordem ordinal de id; igualdade pelo conteúdo |
| `QuestAccepted` | 131 | servidor → só o jogador | `QuestId`, `Progress` (por objetivo); igualdade pelo conteúdo |
| `QuestProgress` | 132 | servidor → só o jogador | `QuestId`, `ObjectiveIndex`, `Value` |
| `QuestCompleted` | 133 | servidor → só o jogador | `QuestId` (entregue) |
| `QuestAbandoned` | 134 | servidor → só o jogador | `QuestId` |
| `QuestRejected` | 135 | servidor → só o jogador | `QuestId`, `Reason` (`QuestRejectReason : byte`: `Unknown = 0`, `UnknownQuest = 1`, `OutOfRange = 2`, `WrongNpc = 3`, `AlreadyActive = 4`, `AlreadyCompleted = 5`, `LevelTooLow = 6`, `MissingPrerequisite = 7`, `TooManyActive = 8`, `NotActive = 9`, `ObjectivesIncomplete = 10`, `InventoryFull = 11`) |
| `NpcQuestMarker` | 136 | servidor → só o jogador | `NpcEntityId`, `Marker` (`QuestMarker`) |
| `GatherRejected` | 137 | servidor → só o jogador | `EntityId`, `Reason` (`GatherRejectReason : byte`: `Unknown = 0`, `OutOfRange = 1`, `NotNeeded = 2`, `InventoryFull = 3`) |
| `QuestRewarded` | 138 | servidor → só o jogador | `QuestId`, `Experience` (`long`, efetivamente ganha; 0 no nível 30), `Items`: lista de `QuestRewardItemState(ItemId, Quantity)` na ordem do arquivo; igualdade pelo conteúdo |

Como o cliente mostra essas mensagens (aviso da recompensa, rastreador, diário, marcadores e minimapa) está em `docs/tecnico/interface-de-missoes.md` (tarefa 6.4, sem mudar o protocolo).

`EntityKind` ganhou `Gatherable = 3`. Na entrada no mundo, a ordem passou a ser `ServerWelcome`, os `EntitySpawned` (cada NPC seguido do seu `NpcQuestMarker` quando não é `None`), `PlayerStatus`, `LearnedSkills`, `InventoryState` e **`ActiveQuests`** (sempre enviada, vazia sem missão). O tratamento dessas mensagens no cliente está em `docs/tecnico/interface-de-missoes.md`.

## Persistência

- Tabela `CharacterQuests` (ativas): `CharacterId` (FK para `Characters`, apaga em cascata), `QuestId` (até 64, `ValdrenDbContext.QuestIdMaxLength`), `Progress` (`integer[]`, não nulo); chave `(CharacterId, QuestId)`. Tabela `CharacterCompletedQuests`: `CharacterId` (FK, cascata), `QuestId` (até 64); chave `(CharacterId, QuestId)`. Migração `20261202190000_AddCharacterQuests`, gerada pelo `dotnet-ef` e com o id ajustado para ordenar depois da `AddCharacterSkills`.
- `CharacterSnapshot` ganhou dois parâmetros opcionais no fim, `ActiveQuests` (cópias de `QuestProgressEntry`, em ordem ordinal) e `CompletedQuests` (ids em ordem ordinal), com nulo igual a nenhuma; os dois entram na igualdade, no hash e no `ToString`. `EfCharacterRepository.SaveSnapshotAsync` troca as linhas das duas tabelas na **mesma transação** do personagem, do inventário, do equipamento e das skills.
- Carga: `ICharacterRepository.LoadQuestsAsync` devolve `SavedQuests` (ativas e concluídas, em ordem ordinal). `CharacterService.EnterAsync` descarta, com uma linha de log, missão (ativa ou concluída) que não existe em `data/quests.json`, sem recusar a entrada (mudar `data/` não tranca o personagem; a próxima gravação apaga as linhas); ativa com tamanho de progresso diferente do número de objetivos volta a zero, com log; valores fora de 0 a `count` são limitados; o progresso de `coletar` é recalculado pelo inventário (`QuestRules.Normalize`).
- Recompensa: não tem tabela própria (nenhuma migração na 6.3). Nível, experiência, inventário e missões da entrega vão numa **só** cópia, gravada pela transação única de `SaveSnapshotAsync`: a experiência é aplicada logo depois do comando, e a sessão é salva depois do passo do mundo pelo `QuestSaveSessions` (a subida de nível pela recompensa não salva à parte). Erro no meio da gravação não deixa estado parcial (teste com Testcontainers).
- Gatilhos: aceitar, entregar e abandonar **salvam** no passo em que acontecem (`Zone.QuestSaveSessions`, juntados em `GameWorld.QuestSaveSessions`, como a subida de nível); o avanço de objetivo vai nos gatilhos de sempre (`docs/tecnico/personagens.md`). O banco nunca é chamado na thread do ciclo.

## Missão de exemplo (provisória)

`data/quests.json` tem a missão principal `coelhos-dos-pastos`, "Carne para a Paliçada", `principal`, nível mínimo 1, sem pré-requisito, dada e recebida pela Capitã Mareth Ivenn, objetivo derrotar 5 `coelho-de-chifre` (Pastos do Moinho), recompensa de 120 de experiência e nenhum item (**provisório**, 6.3). No nó `mareth-boas-vindas` de `data/dialogs.json`, duas escolhas antes de "Até logo.": "Há trabalho nos pastos?" (`aceitar_missao`) e "Os coelhos foram abatidos." (`entregar_missao`). O texto de `mareth-pronto` mudou para não contradizer a missão. Na 6.3 nenhuma zona do jogo ganhou ponto `local` nem `coleta`; os primeiros entraram com as missões da região (8.5, seção abaixo).

## Quadro de avisos (6.5)

O quadro de avisos da Vila de Tharn é o previsto em `docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 3 (missões secundárias repetíveis, opcionais). Os valores são **provisórios** e estão em `docs/design/2026-12-02-valores-provisorios-quadro-de-avisos.md`.

- **NPC sem corpo, de tipo próprio.** `quadro-de-avisos-tharn`, "Quadro de avisos", com `kind: "quadro"` em `data/npcs.json` (`NpcKind.NoticeBoard` em `NpcData.Kind`; NPC sem `kind` é `pessoa`). O tipo fica só nos dados: na rede o quadro continua `EntityKind.Npc` e o cliente interage, mostra o marcador e o diálogo sem mudança. Ponto `npc` no tile (84, 71) da Vila (**provisório**), gravado pelo `tools/gerar-zonas-rascunho.cs`.
- **Diálogo.** Nó `quadro-tharn-avisos`, com uma escolha `aceitar_missao` e uma `entregar_missao` para cada repetível do quadro e "Afastar-se." (`fechar`, a escolha sem condição). A visibilidade é a de sempre (`DialogRules.VisibleChoices`): aceitar aparece quando a missão cabe; entregar, quando está completa.
- **Só repetíveis.** Missão cujo `giverNpcId` é um NPC `quadro` precisa ser `repetivel`; a carga recusa as outras (`quests.json: q: giverNpcId: o quadro de avisos '<id>' só dá missões repetivel`). Assim uma missão não repetível nunca aparece no quadro.
- **Missão de exemplo.** `javalis-nas-cercas`, "Javalis nas Cercas", `repetivel`, dada e recebida pelo quadro, nível mínimo 2, sem pré-requisito, derrotar 6 `javali-do-campo` (Pastos do Moinho), 90 de experiência e nenhum item (**provisório**).
- **Regra de repetição (provisória).** Uma `repetivel` pode ser aceita de novo assim que entregue, sem limite diário nem semanal, quantas vezes o jogador quiser. É o comportamento da 6.2 (a regra 6 de aceitar só recusa concluída que **não** é `repetivel`); limite e reinício por horário ficam fora desta tarefa.
- **Persistência da repetição.** Nada muda no banco (sem migração). A vez atual é a linha de `CharacterQuests` da missão, com o progresso zerado a cada novo aceite (`QuestLog.Start` substitui o progresso); as vezes anteriores ficam representadas por **uma** linha em `CharacterCompletedQuests` (chave `(CharacterId, QuestId)`), que não se repete a cada entrega. Por personagem e missão há no máximo uma linha em cada tabela, por mais que a missão se repita. Não há contador de vezes (se for preciso, é tarefa futura).
- **Protocolo.** Sem mudança: versão 15.

## Missões da região (8.5)

As missões opcionais dos Campos de Tharn, como manda `docs/design/2026-12-01-regiao-campos-de-tharn.md` (seção 5, **decidido**: 12 secundárias, duas por zona, e 5 repetíveis do quadro, uma por faixa). Os textos e números são **provisórios** e estão em `docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md`.

- **Onde ficam.** Só dados: `data/quests.json` (as 12 `secundaria` e as 4 `repetivel` novas, depois das 2 que já existiam), `data/items.json` (9 itens novos do tipo `missao`, os que se coletam), `data/dialogs.json` (as escolhas `aceitar_missao` e `entregar_missao` nos nós iniciais `tobias-inicio`, `doran-inicio`, `olna-inicio` e `quadro-tharn-avisos`, antes da saída; nenhum nó novo) e os pontos novos das zonas, gravados por `tools/gerar-zonas-rascunho.cs` (auxiliares `LocalPoint` e `GatherPoint`).
- **Contagens.** 18 missões (1 `principal`, 12 `secundaria`, 5 `repetivel`), 20 itens (11 do tipo `missao`). Pontos `local`: `moinho-abandonado` (Pastos), `ponte-do-tharn` (Vau) e `casa-da-granja-norte` (Granjas). Pontos `coleta`: 4 de `erva-de-cicatriz` (Pastos), 4 de `junco-do-vau` (Vau), 1 de `insignia-do-vigia` (Colinas), 1 de `caixa-de-cartas` e 4 de `espiga-das-granjas` (Granjas). A Vila e a Orla da Mata não têm `local` nem `coleta`: as missões delas são de `falar`, abate e quedas.
- **Sem NPC novo.** As secundárias são do Velho Tobias (5), do Irmão Doran (5) e da Olna (2); as repetíveis, do quadro de avisos. `data/npcs.json` não muda. Nenhuma mecânica, campo de dados, migração ou mudança de protocolo (continua 18).
- **Regras mantidas.** Nenhuma secundária ou repetível tem `requiredQuests`, e nenhuma principal exige uma delas. Recompensa só de experiência (item `missao` é recusado como recompensa; equipamento fica para as principais). Cada item de `coletar` aparece numa só missão; `pedra-com-marca` e `carta-do-comprador` ficam reservados.
- **Testes.** `tests/Valdren.Tests/RegionQuestsTests.cs` (carga real, contagens, duas secundárias por zona com o alvo de cada objetivo na zona, nível na faixa, os quatro tipos de objetivo, sem pré-requisito, recompensas, quem dá, escolhas no nó inicial, itens de coleta de uma só missão e todo ponto `coleta` servindo a uma missão). Ajustes: `GameDataContentTests` (escolhas de Tobias, Doran, Olna e do quadro, itens), `ServerGameDataLoadingTests` (contagens), `QuestDataLoaderTests` (missões reais antes das de teste), `ItemDataLoaderTests` (tira as missões reais de coleta quando troca os itens), `WorldLoaderTests` (as pastas temporárias com parte das zonas carregam os dados reais sem as missões com `ir_ate`), e os testes de zona dos Pastos (`TharnDraftZonesTests`), do Vau, das Colinas e das Granjas (pontos novos em tile livre, fora de saída e alcançáveis). O auxiliar `TestGameData.RemoveQuests` tira missões e as escolhas delas dos arquivos de teste.

## Missões principais do ato 1 (8.4a)

As 4 missões principais do ato 1 "Chegada" dos Campos de Tharn (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 4, **decidido**), com o set do nível 5 da classe do personagem na última (seção 5, **decidido**; a variação por classe foi decidida pelo dono na issue). Os textos, os números, o item e os pontos são **provisórios** e estão em `docs/design/2026-12-02-valores-provisorios-missoes-ato-1.md`.

- **Onde ficam.** `data/quests.json` (as 4 primeiras do arquivo: `chegada-a-tharn`, `coelhos-dos-pastos`, `a-carroca-roubada` e `ferro-e-pedra`, cada uma exigindo a anterior por `requiredQuests`; a `coelhos-dos-pastos` é a missão de exemplo da 6.3, que virou a 2ª do ato só com o pré-requisito novo), `data/items.json` (o item `pedra-trabalhada`, tipo `missao`, empilhável até 20), `data/dialogs.json` (aceitar e entregar das três novas da Capitã no nó `mareth-boas-vindas` e a entrega da `ferro-e-pedra` no `olna-inicio`, sempre antes de "Até logo."; nenhum nó novo) e os pontos novos dos Pastos do Moinho, gravados por `tools/gerar-zonas-rascunho.cs`.
- **Objetivos.** Os 4 tipos de objetivo do ato: `falar` (Irmão Doran e Olna, na Vila), `derrotar` (5 `coelho-de-chifre` e 6 `saqueador`, nos Pastos), `ir_ate` (`carroca-roubada`, nos Pastos) e `coletar` (3 `pedra-trabalhada` de pontos de coleta, sem quedas, nos Pastos). A `ferro-e-pedra` é dada pela Capitã e entregue à Olna.
- **Recompensa por classe.** A `ferro-e-pedra` lista as 24 peças do set do nível 5 (6 por classe, cada uma com o `classId` da sua classe); na entrega o personagem recebe só as 6 da própria classe (regra em Recompensas).
- **Contagens.** 21 missões (4 `principal`, 12 `secundaria`, 5 `repetivel`); 99 itens (87 equipamentos e 12 do tipo `missao`). Pontos novos nos Pastos: o bloco de madeira da carroça (tiles 44 a 47, fileiras 27 e 28), o `local` `carroca-roubada` em (45, 30) com raio 3 e 4 pontos `coleta` de `pedra-trabalhada` em (42, 27), (49, 27), (42, 30) e (49, 30), com reaparecimento de 30 s.
- **Protocolo e banco.** Sem mudança: o protocolo continua na versão 18 e não há migração.
- **Testes.** `tests/Valdren.Tests/MainQuestsAct1Tests.cs` (as 4 missões em ordem pelos pré-requisitos, textos, quem dá e recebe, níveis, tipos de objetivo, experiência, alvos na zona certa, escolhas nos nós iniciais, a recompensa da última com o `classId` certo e o percurso do ato inteiro sem rede, para as 4 classes, nas zonas reais da Vila e dos Pastos, com o mesmo `QuestLog` e `Inventory` nas duas, terminando com as 6 peças da classe e nenhuma das outras). Ajustes: `QuestDataLoaderTests` (carga do `classId` e as três recusas novas), `QuestRulesTests` (`RewardItemsFor` e `DeliveryExchange` com classe), `QuestTests` (entrega por classe na zona e no passo, com `QuestRewarded` e inventário só com os itens que entraram, e o inventário cheio contando só o que entraria), `RegionQuestsTests` (as 4 principais), `GameDataContentTests` (escolhas da Capitã e da Olna e o pré-requisito da `coelhos-dos-pastos`), `TharnDraftZonesTests` (carroça e pontos novos), `EquipmentSetsTests` e `ServerGameDataLoadingTests` (contagens) e `WorldLoaderTests` (a cascata abaixo). O `TestGameData.RemoveQuests` passou a tirar também, de forma transitiva, as missões que exigem uma missão tirada (e as escolhas delas): tirar as missões com `ir_ate` leva junto a `ferro-e-pedra`.

## Missões principais do ato 2 (8.4b)

As 4 missões principais do ato 2 "O Vau" dos Campos de Tharn (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 4, **decidido**): a Capitã manda atacar o acampamento do Vau, Brask, o Meio-Nome, cai com uma carta e o Velho Tobias reconhece as marcas da torre de vigia das colinas; a pergunta de quem paga pelas pedras fica sem resposta. Os textos, os números, o item e o ponto são **provisórios** e estão em `docs/design/2026-12-02-valores-provisorios-missoes-ato-2.md`. É só conteúdo: nenhuma mecânica, campo de dados, mensagem ou migração.

- **Onde ficam.** `data/quests.json` (logo depois da `ferro-e-pedra`: `olhos-sobre-o-vau`, `o-acampamento-do-vau`, `o-meio-nome` e `as-marcas-da-carta`, cada uma exigindo a anterior por `requiredQuests`; a primeira exige a `ferro-e-pedra`), `data/items.json` (o item `carta-de-brask`, tipo `missao`, não empilhável), `data/dialogs.json` (aceitar e entregar das 3 primeiras e aceitar da última no nó `mareth-boas-vindas`, depois de "O que a carroça levava?"; a entrega da `as-marcas-da-carta` no `tobias-inicio`, antes de "Até logo."; nenhum nó novo) e o ponto novo do Vau do Tharn, gravado por `tools/gerar-zonas-rascunho.cs`.
- **Objetivos.** Os 5 tipos: `ir_ate` (`acampamento-do-vau`), `derrotar` (8 `saqueador` e 4 `saqueador-arqueiro`, no Vau), `chefe` (`brask-o-meio-nome`, o primeiro `chefe` de missão real), `coletar` (1 `carta-de-brask`, queda do Brask a 100 %) e `falar` (Velho Tobias, na Vila). A `as-marcas-da-carta` é dada pela Capitã e entregue ao Tobias; a carta sai do inventário na entrega da `o-meio-nome` (todo item de `coletar` sai na entrega). O comportamento do Brask (tarefa 8.7) está em `docs/tecnico/chefes.md`.
- **Contagens.** 25 missões (8 `principal`, 12 `secundaria`, 5 `repetivel`); 100 itens (87 equipamentos e 13 do tipo `missao`). Ponto novo no Vau: o `local` `acampamento-do-vau` em (64, 60), raio 3, no canto sudoeste da paliçada, por fora dela (`nextobjectid` de 23 para 24).
- **Protocolo e banco.** Sem mudança: o protocolo continua na versão 18 e não há migração.
- **Testes.** `tests/Valdren.Tests/MainQuestsAct2Tests.cs` (as 4 missões encadeadas a partir da `ferro-e-pedra`, textos, quem dá e recebe, níveis, tipos de objetivo, experiência, a carta como item de uma só missão com a queda do Brask, alvos na zona certa, escolhas nos nós iniciais, textos que perguntam quem paga sem responder e o percurso do ato inteiro sem rede, para as 4 classes, nas zonas reais da Vila e do Vau, começando com as 4 do ato 1 concluídas e terminando com as 8 principais concluídas e nenhuma carta no inventário). O percurso usa `tests/Valdren.Tests/QuestWalkthrough.cs`, o auxiliar extraído do `MainQuestsAct1Tests` (zonas reais à escolha, `QuestLog` inicial e nível opcionais, `GoToPastos`, `GoToVau`, `GoToVila`, `Choose`, `Talk`, `Kill`, `Gather` e o `WalkIntoLocal` genérico); o percurso do ato 2 usa o personagem no nível 15, porque sem regeneração o mago de nível 10 não aguenta os 12 abates seguidos do acampamento. Ajustes: `MainQuestsAct1Tests` (passa a usar o auxiliar; a cadeia confere as 4 primeiras principais), `RegionQuestsTests` (as 8 principais), `VauDoTharnZoneTests` (o ponto novo, fora da paliçada), `GameDataContentTests` (escolhas da Capitã e do Tobias e a entrega de principal no nó do Tobias), `EquipmentSetsTests` e `ServerGameDataLoadingTests` (contagens).

## Missões principais do ato 3 (8.4c)

As 4 missões principais do ato 3 "O Sinal nas Colinas" dos Campos de Tharn (`docs/design/2026-12-01-regiao-campos-de-tharn.md`, seção 4, **decidido**): na torre de vigia das Colinas do Vigia o jogador acha o sinal de um culto; nas Granjas Queimadas os primeiros mortos do antigo reino se levantam, sem que ninguém saiba por quê; o rastro leva ao santuário escondido na Orla da Mata; o Arauto Cinzento cai com um pedaço de metal escuro com a marca da coroa, que o jogador leva à Capitã, e ela o manda ao Posto Ardun, no Bosque de Ysmer. A última dá o set e a arma do nível 10 da classe. Os textos, os números, os itens e os pontos são **provisórios** e estão em `docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md`. É só conteúdo: nenhuma mecânica, campo de dados, mensagem ou migração.

- **Onde ficam.** `data/quests.json` (logo depois da `as-marcas-da-carta`: `o-sinal-nas-colinas`, `os-mortos-das-granjas`, `o-rastro-ate-a-mata` e `o-arauto-cinzento`, cada uma exigindo a anterior por `requiredQuests`; a primeira exige a `as-marcas-da-carta`), `data/items.json` (os itens `sinal-do-culto` e `fragmento-de-metal-escuro`, tipo `missao`, não empilháveis), `data/dialogs.json` (aceitar e entregar das 4 no nó `mareth-boas-vindas`, depois de "O que fazemos com a carta?"; nenhum nó novo) e os pontos novos das Colinas, das Granjas e da Orla, gravados por `tools/gerar-zonas-rascunho.cs`.
- **Objetivos.** `ir_ate` (`torre-de-vigia`, `cemiterio-das-granjas` e `santuario-da-orla`), `coletar` (1 `sinal-do-culto` de ponto de coleta, sem quedas, e 1 `fragmento-de-metal-escuro`, queda do Arauto a 100 %), `derrotar` (6 `morto-das-granjas` e 6 `acolito-do-culto`) e `chefe` (`arauto-cinzento`). As 4 são dadas e recebidas pela Capitã. O comportamento do Arauto (tarefa 8.7) está em `docs/tecnico/chefes.md`.
- **Recompensa por classe.** A `o-arauto-cinzento` lista os 30 itens do nível 10 (set e arma de cada classe, com o escudo do DK e do Healer, cada um com o `classId` da sua classe); na entrega o personagem recebe só os da própria classe.
- **Contagens.** 29 missões (12 `principal`, 12 `secundaria`, 5 `repetivel`); 102 itens (87 equipamentos e 15 do tipo `missao`). Pontos novos: nas Colinas, o `local` `torre-de-vigia` em (40, 74), raio 3, e a `coleta` `sinal-do-culto` em (37, 71), 30 s, os dois no interior da torre (`nextobjectid` de 16 para 18); nas Granjas, o `local` `cemiterio-das-granjas` em (140, 20), raio 3, no interior do cemitério (`nextobjectid` de 26 para 27); na Orla, o `local` `santuario-da-orla` em (56, 92), raio 2, na clareira do santuário, fora do muro (`nextobjectid` de 17 para 18).
- **Protocolo e banco.** Sem mudança: o protocolo continua na versão 18 e não há migração.
- **Testes.** `tests/Valdren.Tests/MainQuestsAct3Tests.cs` (as 12 principais em ordem e as 4 do ato encadeadas a partir da `as-marcas-da-carta`, textos, quem dá e recebe, níveis, experiência, objetivos exatos, o Arauto com `boss`, os dois itens de uma só missão, alvos na zona certa, escolhas no nó da Capitã, a recompensa do nível 10 por classe, textos que plantam sem responder e o percurso do ato inteiro sem rede, para as 4 classes, nas zonas reais da Vila, das Colinas, das Granjas e da Orla, começando com as 8 principais dos atos 1 e 2 concluídas e terminando com as 12 concluídas, sem sinal nem fragmento e com os itens do nível 10 da classe). O `QuestWalkthrough` ganhou `GoToColinas`, `GoToGranjas`, `GoToOrla`, o `Heal` (cura no Irmão Doran) e um limite de passos opcional no `Kill`; o percurso do ato 3 usa o personagem no nível 25 desde a tarefa 8.7 (era 20), com a cura antes de cada missão de combate (no 15, o mago morre nos mortos das Granjas e o DK e o arqueiro, no Arauto; com o comportamento do chefe, no 20 o mago morre no Arauto). Ajustes: `MainQuestsAct2Tests` (a cadeia confere as 8 primeiras principais), `RegionQuestsTests` (as 12 principais; só a Vila fica sem `local` e `coleta`, a Orla continua sem `coleta`), `ColinasDoVigiaZoneTests` (os dois pontos da torre, únicos pontos no interior, e a insígnia pelo id), `GranjasQueimadasZoneTests` (o ponto do cemitério), `OrlaDaMataZoneTests` (os pontos de monstro filtrados e o ponto do santuário, alcançável só pelo corredor), `GameDataContentTests` (escolhas da Capitã), `EquipmentSetsTests` e `ServerGameDataLoadingTests` (contagens).

## Testes

- `tests/Valdren.Tests/QuestDataLoaderTests.cs`: carga de `quests.json` e cada recusa, com a mensagem exata (categoria, nível, NPC, tipo de objetivo, campo de outro tipo, `count`, referências, item que não é de missão, chefe sem `boss`, quedas, pré-requisito inexistente, a própria missão, ciclo e item coletado em duas missões); na 6.3, a carga de `rewards` e as recusas novas (experiência negativa, item inexistente, item do tipo `missao`, quantidade menor que 1, lista vazia, item repetido, campo desconhecido ou repetido).
- `tests/Valdren.Tests/InventoryTests.cs`: `TryExchange` (cabe só pela retirada, recusa `Full` e `NotEnough` sem mudar nada, espaços mudados sem repetição, listas vazias).
- Recompensas em `tests/Valdren.Tests/QuestTests.cs`: entrega com experiência e item (inventário, `QuestRewarded`, `PlayerStatus`, ordem das mensagens e uma só cópia com tudo), recusa por inventário cheio sem mudar nada, entrega que cabe só pelo item de `coletar` que sai, subida de vários níveis (`EntityLevelUp`, atributos e vida cheia), nível 30 (experiência 0 e itens entregues) e desconexão no mesmo passo salvando com a experiência. `QuestPersistenceTests` ganhou o erro no meio da transação da entrega.
- `tests/Valdren.Tests/QuestRulesTests.cs`: regras puras (ordem das recusas, visibilidade, marcador, avanço, `coletar` pelo inventário, normalização, limite).
- `tests/Valdren.Tests/QuestTests.cs`: zona e `GameStep` sem rede: aceitar pelo diálogo e as recusas, cada tipo de objetivo, pré-requisito, item que cai só com a missão ativa e o objetivo incompleto, coleta com reaparecimento, abandonar tirando os itens, limite de 20, entregar, repetível, marcadores (entrada, mudanças, saída da vista), `ActiveQuests` na entrada, `AbandonQuest` pelo passo, salvamento ao aceitar e entregar, as missões na troca de zona e na cópia de salvamento.
- `tests/Valdren.Tests/Persistence/QuestPersistenceTests.cs` (Testcontainers): salvar e carregar ativas e concluídas, troca do conjunto, isolamento entre personagens, erro no meio sem gravação parcial, cascata e a entrada descartando id inválido com log.
- Ajustes: `DialogDataLoaderTests` (ações e `questId`), `DialogRulesTests` (escolha com missão), `DialogActionRegistryTests` (quatro ações), `GameDataLoaderTests` (`quests` no fim de `DefaultSpecs`, `boss`), `GameDataContentTests` (a missão real e as escolhas da Capitã), `TmjZoneReaderTests`, `WorldLoaderTests` e `ServerZoneLoadingTests` (pontos `local` e `coleta` e as falhas de carga), `MessageCodecTests` e `ProtocolTests` (versão 14, tags e enums; versão 15, tag 138 e `InventoryFull` na 6.3), `MigrationTests` (tabelas, chaves e cascata), `CharacterServiceTests` (carga com missões) e `GameStepTests` (`ActiveQuests` no fim da entrada).
- Quadro de avisos (6.5): `DialogDataLoaderTests` (`kind` ausente é `Person`, `quadro` é `NoticeBoard`, valor desconhecido e de outro tipo recusados); `QuestDataLoaderTests` (missão `principal` ou `secundaria` dada por `quadro` recusada, `repetivel` aceita); `QuestTests` (no quadro de teste, aceitar, completar, entregar e aceitar de novo três vezes, com progresso zerado, ativa e concluída ao mesmo tempo e a recompensa de novo a cada entrega; o quadro é uma entidade `Npc` comum; não repetível de NPC comum sem a escolha de aceitar depois de entregue e com `AlreadyCompleted` no aceite direto; marcador do quadro voltando a `Available` depois da entrega); `QuestPersistenceTests` (repetível ativa e concluída ao mesmo tempo e o ciclo aceitar → entregar → aceitar salvando a cada passo, com no máximo uma linha por tabela); `GameDataContentTests` (o quadro real, o nó dele, só repetíveis no quadro e a `javalis-nas-cercas`); `TharnDraftZonesTests` (o quadro em (84, 71), tile livre, fora de saída, entidade `Npc`); contagens de NPCs em `ServerZoneLoadingTests`, `ServerGameDataLoadingTests` e `WorldLoaderTests`.
- Grupo (7.2): `tests/Valdren.Tests/PartyStepTests.cs` (`derrotar` e queda de item para cada membro elegível com a missão, na ordem dos elegíveis; membro fora do grupo não avança; a repetível `javalis-nas-cercas` avançando para dois membros pelo `GameStep`). Os testes de missão de antes passam sem mudança (jogo solo igual).
- As missões de teste ficam em `tests/Valdren.Tests/GameData/missoes-de-teste/` (cinco tipos, pré-requisito, `repetivel`, queda, um chefe de teste e o quadro de teste `quadro-de-teste` com a repetível `teste-aviso`) e são somadas aos dados reais pelo `TestQuests`; nunca aparecem no jogo. O mapa de teste com `local` e `coleta` é `tests/Valdren.Tests/Zones/pontos-de-missao.tmj`.

## O que fica fora

- Escolha entre recompensas e moeda (fora da 6.3). A recompensa por classe e o set do nível 5 entraram na 8.4a; o set e a arma do nível 10, na 8.4c. A recompensa de missão não é dividida em grupo: cada um entrega a própria missão.
- Limite diário ou semanal das repetíveis e contador de vezes (a regra de repetição atual é provisória).
- Item de missão no chão (queda com inventário cheio se perde).
- Os pontos `local` e `coleta` das missões opcionais entraram na 8.5; os do ato 1, na 8.4a; o do ato 2, na 8.4b; os do ato 3, na 8.4c. O comportamento dos chefes reais entrou na 8.7: ver `docs/tecnico/chefes.md`.

## Crédito do `chefe` e as missões dos chefes (8.7)

Desde a tarefa 8.7 (**provisório**, ver `docs/tecnico/chefes.md`), o `chefe` de um chefe avança para todo jogador da tabela de dano dele ainda na zona (vivo ou morto) e para os elegíveis do grupo de quem recebe, uma vez cada; o `derrotar` e as quedas de item de missão seguem a regra de antes (quem recebe o abate e os elegíveis do grupo dele).

Consequência nas missões `o-meio-nome` e `o-arauto-cinzento`, em que o `chefe` vem antes do `coletar` da queda do próprio chefe (a `carta-de-brask` e o `fragmento-de-metal-escuro`, a 100 %): um jogador de fora do grupo que bateu mas não recebeu o abate completa o `chefe` e fica sem o item; para fechar a missão, precisa receber um abate depois (ser quem mais bateu, ou estar no grupo de quem recebe). Ponto **a revisar pelo Lucas**, nas Pendências de `docs/design/2026-12-02-valores-provisorios-chefes.md` (alternativa: estender a queda à tabela de dano). Com um jogador só, nada muda: ele recebe o `chefe` uma vez e o item uma vez.

- Testes: `QuestTests.Boss_CreditsEveryoneInTheDamageTable_WithoutAGroup` e `BossZoneTests.Brask_Death_CreditsTheBossToEveryoneWhoHitHim_TheLetterOnlyToTheRecipient`.
