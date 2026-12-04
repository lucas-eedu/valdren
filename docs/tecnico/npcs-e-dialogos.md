# NPCs e diálogo com escolhas

Data: 2026-12-02

Status: regras da tarefa 6.1 (issue #64). Aplica a decisão 9 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decidida**: o conteúdo fica em `data/` e o comportamento em código, ligado pelo id. Os números e textos marcados como provisórios estão em `docs/design/2026-12-02-valores-provisorios-npcs-e-dialogos.md`.

É a base dos mestres de classe (4.3, ver `docs/tecnico/mestres-e-barra-de-skills.md`), das missões (6.2) e dos NPCs da vila (8.2). Os exemplos são os NPCs da Vila de Tharn: a Capitã Mareth Ivenn, os quatro mestres de classe, o quadro de avisos e, desde a 8.2 (issue #77), o Irmão Doran (curandeiro do templo, com a ação `curar`), Olna, a ferreira, e o Velho Tobias. Os textos e as posições provisórios da 8.2 estão em `docs/design/2026-12-02-valores-provisorios-npcs-da-vila.md`.

## Dados

- `data/npcs.json`: cada NPC tem `id`, `name`, `dialog` (o nó inicial) e o tipo opcional `kind` (tarefa 6.5): `pessoa` (padrão, quando ausente) ou `quadro` (`NpcKind.Person` e `NpcKind.NoticeBoard` em `NpcData.Kind`). O exemplo de `quadro` é o quadro de avisos da Vila de Tharn (`quadro-de-avisos-tharn`, "Quadro de avisos", nó `quadro-tharn-avisos`), que só dá missões `repetivel` (ver `docs/tecnico/missoes.md`). Formato em `docs/tecnico/formato-de-dados.md`.
- `data/dialogs.json`: um elemento por **nó**, com `text` (a fala do NPC) e `choices`. Cada escolha tem `text`, exatamente um de `next` (outro nó) ou `action` (id de ação), as condições opcionais `minLevel` e `classId`, só com a ação `ensinar-skill` o `skillId` (obrigatório nela) e só com as ações `aceitar_missao` e `entregar_missao` o `questId` (obrigatório nelas; tarefa 6.2). Todo nó precisa de pelo menos uma escolha sem condição (escolha com `questId` conta como com condição). Ciclos entre nós são permitidos.
- Os ids de ação conhecidos ficam em `DialogActionIds` (`src/Valdren.Shared/Data/`), porque o cliente usa o mesmo carregador: `fechar`, `ensinar-skill`, `aceitar_missao`, `entregar_missao` e `curar`.
- Escolhas visíveis (`DialogRules.VisibleChoices`, biblioteca compartilhada): as do nó com `minLevel` até o nível do personagem e `classId` igual à classe dele (comparação exata), quando presentes, na ordem do arquivo, cada uma com o índice original. A escolha de missão só aparece com o contexto das missões (`QuestChoiceContext`: dados, estado das missões do personagem e o NPC do diálogo) e quando a missão cabe: `aceitar_missao` quando o NPC dá a missão, ela não está ativa, não foi concluída (ou é `repetivel`), o nível chega ao mínimo e os pré-requisitos estão concluídos (o limite de 20 ativas não esconde); `entregar_missao` quando o NPC recebe a missão, ela está ativa e todos os objetivos estão completos. Regras em `docs/tecnico/missoes.md`.

## NPC na zona

- Cada ponto `npc` do mapa (`docs/tecnico/formato-de-zona.md`) é resolvido contra `data/npcs.json` em `Zone.FromMap`. Id inexistente, tile bloqueado ou dentro de saída falham na carga, com mensagem em português citando a zona, o tile e o id; o `WorldLoader` devolve o erro e o servidor sai com código 3, como nos monstros.
- O NPC vira uma entidade `EntityKind.Npc`, parada, sem IA e sem perfil de combate, com nível 1 no `EntitySpawned`. Aparece e some pelas regras de setor como as outras entidades. O `kind` não muda isso: o quadro de avisos também é `EntityKind.Npc` na rede (o tipo fica só nos dados, sem mudança de protocolo). Desde a #221, o cliente acha o NPC pelo nome que chega no `EntitySpawned` (`GameData.TryGetNpcByName`) só para desenhar a aparência: boneco em camadas para `pessoa` com `appearance`, placa de madeira para `quadro` e o círculo verde quando o NPC não tem aparência ou o nome não está nos dados (ver `docs/tecnico/boneco-em-camadas.md`).
- NPC nunca recebe dano: o ataque básico só atinge monstro, a skill `inimigo` recusa o NPC com `InvalidTarget` e a área no chão só atinge monstros (`docs/tecnico/combate.md`). Vale também em zona não segura.

## Regras do diálogo

A zona guarda por jogador o diálogo aberto: a entidade do NPC, o nó atual e o mapa índice visível → índice original, congelado no momento em que o nó foi mostrado. Todas as respostas vão **só ao próprio jogador**.

### Interagir (`InteractWithEntity`)

1. Jogador morto ou fora da zona: ignorado, sem resposta.
2. Item de coleta (`EntityKind.Gatherable`, tarefa 6.2) visível: é o pedido de pegar o item, com as respostas `GatherRejected` e sem abrir nem fechar diálogo (`docs/tecnico/missoes.md`). O item no chão do auto-loot (#231) também chega como `Gatherable` e é conferido antes: só o dono pega (`GatherRejected(NotYours)` para os outros; ver `docs/tecnico/2026-12-04-auto-loot.md`).
3. Entidade inexistente, de outra zona, fora da área de interesse, o próprio jogador ou que não é NPC, item no chão nem item de coleta: `DialogRejected(InvalidTarget)`.
4. NPC a mais de `ZoneOptions.NpcInteractRangeTiles` (3, **provisório**) pela distância de Chebyshev: `DialogRejected(OutOfRange)`. Não exige linha de visão (**provisório**).
5. Jogador com karma maior que 0 (#238, decidido por delegação, a revisar): `DialogRejected(Karma)`, sem abrir o diálogo e sem avançar `falar`; os NPCs não atendem quem carrega karma (ver `docs/tecnico/pvp.md`). Item de coleta, item no chão, troca e loja de jogador continuam liberados.
6. Aceito: avança os objetivos `falar` do NPC nas missões ativas (`QuestProgress`), abre o diálogo no nó inicial do NPC (substitui o que estava aberto, com o mesmo NPC ou outro) e envia `DialogShown` com o nome do NPC, o texto do nó e os textos das escolhas visíveis. O `falar` vem antes das escolhas, para a entrega já aparecer na mesma conversa.

Vale em zona segura e fora dela.

### Escolher (`ChooseDialogOption`)

1. Jogador morto ou fora da zona: ignorado.
2. Sem diálogo aberto: `DialogRejected(NoDialogOpen)`.
3. NPC a mais do alcance na hora (ou fora da zona): fecha com `DialogClosed`, sem olhar o índice. Na prática não acontece, porque o passo já fecha antes (abaixo).
4. Índice fora da lista visível (negativo ou grande demais): `DialogRejected(InvalidChoice)`, e o diálogo continua aberto no mesmo nó.
5. Escolha com `next`: vai ao nó e envia `DialogShown` com as escolhas visíveis recalculadas.
6. Escolha com `action`: executa a ação do registro; se ela pede, fecha com `DialogClosed`. `fechar` só fecha. `ensinar-skill` fecha só quando o jogador aprende; na recusa (`SkillLearnRejected`) o diálogo continua aberto no mesmo nó. `aceitar_missao` e `entregar_missao` fecham quando aceitam ou entregam (o `QuestAccepted` ou o `QuestCompleted` vem antes do `DialogClosed`); na recusa (`QuestRejected`) o diálogo continua aberto no mesmo nó. `curar` fecha quando cura; em combate é recusada com `DialogRejected(InCombat)` e o diálogo continua aberto no mesmo nó.

### Fechar sem escolher

- **Afastar-se**: depois do movimento dos jogadores em cada passo, quem tem diálogo aberto com NPC a mais do alcance recebe `DialogClosed` no mesmo passo do movimento.
- **Morrer**: a morte por dano de monstro fecha o diálogo com `DialogClosed`.
- **Trocar de zona ou desconectar**: a entidade sai da zona e o diálogo é descartado sem mensagem. O diálogo não é gravado no banco.

## Registro de ações

`DialogActionRegistry` (`src/Valdren.Server/World/`) é um dicionário id → `DialogAction`, que recebe o contexto (`DialogActionContext`: a zona, a sessão, a entidade do NPC e a escolha feita, `DialogChoiceData`, com os campos extras da ação como o `skillId`) e devolve se o diálogo fecha. `DialogActionRegistry.Default` cobre exatamente `DialogActionIds.All` (teste em `DialogActionRegistryTests`):

- `fechar`: só fecha.
- `ensinar-skill`: chama `Zone.TeachSkill` com o `skillId` da escolha (regras em `docs/tecnico/mestres-e-barra-de-skills.md`) e fecha só quando o jogador aprende.
- `aceitar_missao` e `entregar_missao` (tarefa 6.2): chamam `Zone.AcceptQuest` e `Zone.DeliverQuest` com o `questId` da escolha (regras em `docs/tecnico/missoes.md`) e fecham só quando aceitam ou entregam. Os ids usam sublinhado, como escritos na issue (**provisório**; o `ensinar-skill` usa hífen).
- `curar` (tarefa 8.2): chama `Zone.HealAtNpc` (`src/Valdren.Server/World/Zone.Heal.cs`). Sessão fora da zona ou jogador morto: ignorado, sem mensagem, e o diálogo fica. Jogador em combate (o estado de 5 s de `docs/tecnico/combate.md`): `DialogRejected(InCombat)`, vida e mana não mudam e o diálogo continua aberto no mesmo nó. Senão vida e mana ficam cheias (`Vitals.RestoreFull`) e o diálogo fecha. Sem custo nem recarga e sem `EntityHealed` (**provisório**): o aviso é o `PlayerStatus` do fim do passo seguinte, porque a cura entra numa lista pendente que o `Zone.Step` copia para `StatusChangedSessions` depois de limpá-la (os pedidos de diálogo chegam antes do passo). As barras do grupo mostram a cura no estado periódico do grupo, que lê a vida ao vivo. Usada pelo Irmão Doran.

Para criar uma ação: acrescente o id em `DialogActionIds.All`, o manipulador em `DialogActionRegistry.Default`, e use o id no `action` de `data/dialogs.json`. Campo extra que a ação precise vai na escolha, validado pelo carregador (como o `skillId` e o `questId`).

## Protocolo, versão 12 (atual: 18)

A versão 13 acrescenta as mensagens do aprendizado (`SkillLearned`, `SkillLearnRejected`, `LearnedSkills`, tags 127 a 129), descritas em `docs/tecnico/mestres-e-barra-de-skills.md`. A versão 14 acrescenta as das missões (`AbandonQuest` tag 17, `ActiveQuests` a `GatherRejected` tags 130 a 137, `EntityKind.Gatherable = 3` e o `NpcQuestMarker` logo depois do `EntitySpawned` de cada NPC com marcador), descritas em `docs/tecnico/missoes.md`. A versão 18 acrescenta `DialogRejectReason.InCombat = 5`, usado pela ação `curar`; nenhuma tag mudou.

| Mensagem | Tag | Direção | Conteúdo |
| --- | --- | --- | --- |
| `InteractWithEntity` | 15 | cliente → servidor | `EntityId` |
| `ChooseDialogOption` | 16 | cliente → servidor | `ChoiceIndex`: índice na lista do último `DialogShown` |
| `DialogShown` | 124 | servidor → só o jogador | `NpcEntityId`, `NpcName`, `Text`, `Choices` (textos das escolhas visíveis); igualdade pelo conteúdo do array |
| `DialogClosed` | 125 | servidor → só o jogador | `NpcEntityId` |
| `DialogRejected` | 126 | servidor → só o jogador | `Reason` (`DialogRejectReason`) |

`DialogRejectReason : byte`: `Unknown = 0`, `InvalidTarget = 1`, `OutOfRange = 2`, `NoDialogOpen = 3`, `InvalidChoice = 4`, `InCombat = 5` (versão 18: ação recusada porque o jogador está em combate; o diálogo continua aberto; texto no cliente: "Você está em combate. Volte quando a luta acabar."), `Karma = 6` (versão 26, #238: o jogador tem karma e o NPC não atende; texto no cliente: "Ninguém aqui fala com quem carrega sangue inocente."). Nenhuma tag antiga mudou.

O `GameStep` repassa os dois pedidos ao `GameWorld`, que entrega à zona da sessão (como o `SelectTarget`).

## Janela de diálogo no cliente

A janela de diálogo (`client/Screens/DialogWindow.cs`) veio da 4.3, foi completada na 6.4 e ganhou o controle pelo teclado na #227. O primeiro clique esquerdo num NPC só o escolhe como alvo; o segundo clique nele, já escolhido, manda `InteractWithEntity`. A tecla F (`InteractKey`, em `src/Valdren.Shared/Dialogs/`) manda `InteractWithEntity` do alvo, quando é NPC ou item de coleta ao alcance, ou senão do NPC mais próximo ao alcance (`NpcInteraction`, 3 tiles, o mesmo alcance do servidor); sem NPC por perto, não faz nada (o antigo aviso "Selecione um NPC." saiu). Com um NPC ao alcance e a janela fechada, aparece a dica "F — Falar". O `DialogShown` abre a janela no centro inferior da tela, com o nome do NPC, a fala, um botão numerado por escolha ("1. texto") e um rodapé com as teclas; o clique num botão, a tecla do número (1 a 9, com precedência sobre a barra de skills enquanto a janela está visível) ou a tecla F (a primeira opção visível; decidido por delegação, 2026-12-03, a revisar) manda `ChooseDialogOption` com o índice da lista, uma escolha por vez até a resposta do servidor (`DialogReplyGate`, prazo de 1000 ms). `DialogClosed`, `ZoneChange`, a morte do próprio jogador e a desconexão escondem a janela; Esc, o primeiro da cadeia do Esc, a esconde só no cliente. `DialogRejected` vira um aviso curto na tela. A ordem das escolhas em `data/dialogs.json` põe as de missão primeiro e, nos nós de conversa, "Até logo." antes de "Voltar.", para o F repetido percorrer as falas e terminar (ver `docs/design/2026-12-04-valores-provisorios-dialogo-pelo-teclado.md`). Marcadores de NPC, rastreador e diário de missões estão em `docs/tecnico/interface-de-missoes.md`.

Desde a #228, a chegada da caminhada automática a um NPC (duplo clique numa missão) abre a conversa pelo mesmo `InteractWithEntity` da tecla F, com o NPC escolhido como alvo antes; ver `docs/tecnico/caminhada-automatica.md`.

## Testes

- `tests/Valdren.Tests/DialogDataLoaderTests.cs`: carga de `dialogs.json` e `npcs.json` e cada recusa, com a mensagem exata.
- `tests/Valdren.Tests/DialogRulesTests.cs`: escolhas visíveis por nível e classe.
- `tests/Valdren.Tests/NpcDialogTests.cs`: NPC de ponto `npc` na zona; interagir perto, a exatamente 3 e longe; alvos inválidos; navegar entre nós; condição esconde a escolha e os índices seguem a lista visível; `fechar`; afastar-se fecha no passo do movimento; morte fecha; escolha sem diálogo e índice inexistente; NPC sem dano (ataque básico, skill `inimigo` e área) em zona não segura; `DialogShown` só para o próprio jogador.
- `tests/Valdren.Tests/DialogActionRegistryTests.cs`: o registro cobre exatamente `DialogActionIds.All` (`fechar`, `ensinar-skill`, `aceitar_missao`, `entregar_missao` e `curar`); `curar` com jogador fora da zona é ignorada e mantém o diálogo.
- `tests/Valdren.Tests/HealActionTests.cs`: a ação `curar` pelo diálogo; fora de combate enche vida e mana, fecha com `DialogClosed` e a sessão entra em `StatusChangedSessions` no passo seguinte; em combate só `DialogRejected(InCombat)`, sem mudar vida nem mana e com o diálogo aberto no mesmo nó; fora de combate de novo, a mesma escolha cura.
- `tests/Valdren.Tests/GameDataContentTests.cs`: os nove NPCs da Vila, as conversas da Capitã e os diálogos do Irmão Doran, de Olna e do Velho Tobias (sem missão e sempre com saída `fechar`).
- `tests/Valdren.Tests/DialogKeyOrderContentTests.cs` (#227): em todo nó de `data/dialogs.json`, as escolhas de missão vêm antes das outras e a primeira é aceitar ou entregar; o nó inicial de cada NPC termina com `fechar`; nos nós de conversa, "Até logo." vem antes de "Voltar."; e seguir a primeira escolha sem condição a partir do nó inicial chega a uma ação sem repetir nó.
- `tests/Valdren.Tests/InteractKeyTests.cs`, `NpcInteractionTests.cs` e `DialogReplyGateTests.cs` (#227): a tecla F, o NPC mais próximo (com o alcance igual ao do servidor) e o portão de uma escolha por vez.
- `tests/Valdren.Tests/QuestTests.cs`: as ações de missão pelo diálogo, o `falar` ao conversar e a coleta pelo `InteractWithEntity` (ver `docs/tecnico/missoes.md`).
- `tests/Valdren.Tests/SkillLearningTests.cs`: a ação `ensinar-skill` na zona e pelo diálogo (ver `docs/tecnico/mestres-e-barra-de-skills.md`).
- `tests/Valdren.Tests/MessageCodecTests.cs`, `GameStepTests.cs`, `TharnDraftZonesTests.cs` e `WorldLoaderTests.cs`: tags e ida e volta das mensagens, o repasse do `GameStep`, os NPCs da Vila nas posições provisórias e as falhas de carga dos pontos `npc`.

## O que fica fora

- Avisar o servidor quando o jogador fecha a conversa com Esc (exigiria mensagem nova; ver `docs/tecnico/interface-de-missoes.md`).
- Mostrar `offerText`, `progressText` e `completionText` dentro da janela de diálogo (o `DialogShown` não diz qual missão a conversa oferece).
- NPCs que andam, loja e outras ações: tarefas seguintes, pelo registro de ações.
- Linha de visão para conversar e tempo máximo de conversa.
