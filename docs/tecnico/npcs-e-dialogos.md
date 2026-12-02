# NPCs e diálogo com escolhas

Data: 2026-12-02

Status: regras da tarefa 6.1 (issue #64). Aplica a decisão 9 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decidida**: o conteúdo fica em `data/` e o comportamento em código, ligado pelo id. Os números e textos marcados como provisórios estão em `docs/design/2026-12-02-valores-provisorios-npcs-e-dialogos.md`.

É a base dos mestres de classe (4.3), das missões (6.2) e dos NPCs da vila (8.2). O exemplo é a Capitã Mareth Ivenn, na Vila de Tharn.

## Dados

- `data/npcs.json`: cada NPC tem `id`, `name` e `dialog` (o nó inicial). Formato em `docs/tecnico/formato-de-dados.md`.
- `data/dialogs.json`: um elemento por **nó**, com `text` (a fala do NPC) e `choices`. Cada escolha tem `text`, exatamente um de `next` (outro nó) ou `action` (id de ação), e as condições opcionais `minLevel` e `classId`. Todo nó precisa de pelo menos uma escolha sem condição. Ciclos entre nós são permitidos.
- Os ids de ação conhecidos ficam em `DialogActionIds` (`src/Valdren.Shared/Data/`), porque o cliente usa o mesmo carregador; hoje só `fechar`.
- Escolhas visíveis (`DialogRules.VisibleChoices`, biblioteca compartilhada): as do nó com `minLevel` até o nível do personagem e `classId` igual à classe dele (comparação exata), quando presentes, na ordem do arquivo, cada uma com o índice original.

## NPC na zona

- Cada ponto `npc` do mapa (`docs/tecnico/formato-de-zona.md`) é resolvido contra `data/npcs.json` em `Zone.FromMap`. Id inexistente, tile bloqueado ou dentro de saída falham na carga, com mensagem em português citando a zona, o tile e o id; o `WorldLoader` devolve o erro e o servidor sai com código 3, como nos monstros.
- O NPC vira uma entidade `EntityKind.Npc`, parada, sem IA e sem perfil de combate, com nível 1 no `EntitySpawned`. Aparece e some pelas regras de setor como as outras entidades.
- NPC nunca recebe dano: o ataque básico só atinge monstro, a skill `inimigo` recusa o NPC com `InvalidTarget` e a área no chão só atinge monstros (`docs/tecnico/combate.md`). Vale também em zona não segura.

## Regras do diálogo

A zona guarda por jogador o diálogo aberto: a entidade do NPC, o nó atual e o mapa índice visível → índice original, congelado no momento em que o nó foi mostrado. Todas as respostas vão **só ao próprio jogador**.

### Interagir (`InteractWithEntity`)

1. Jogador morto ou fora da zona: ignorado, sem resposta.
2. Entidade inexistente, de outra zona, fora da área de interesse, o próprio jogador ou que não é NPC: `DialogRejected(InvalidTarget)`.
3. NPC a mais de `ZoneOptions.NpcInteractRangeTiles` (3, **provisório**) pela distância de Chebyshev: `DialogRejected(OutOfRange)`. Não exige linha de visão (**provisório**).
4. Aceito: abre o diálogo no nó inicial do NPC (substitui o que estava aberto, com o mesmo NPC ou outro) e envia `DialogShown` com o nome do NPC, o texto do nó e os textos das escolhas visíveis.

Vale em zona segura e fora dela.

### Escolher (`ChooseDialogOption`)

1. Jogador morto ou fora da zona: ignorado.
2. Sem diálogo aberto: `DialogRejected(NoDialogOpen)`.
3. NPC a mais do alcance na hora (ou fora da zona): fecha com `DialogClosed`, sem olhar o índice. Na prática não acontece, porque o passo já fecha antes (abaixo).
4. Índice fora da lista visível (negativo ou grande demais): `DialogRejected(InvalidChoice)`, e o diálogo continua aberto no mesmo nó.
5. Escolha com `next`: vai ao nó e envia `DialogShown` com as escolhas visíveis recalculadas.
6. Escolha com `action`: executa a ação do registro; se ela pede, fecha com `DialogClosed`. `fechar` só fecha.

### Fechar sem escolher

- **Afastar-se**: depois do movimento dos jogadores em cada passo, quem tem diálogo aberto com NPC a mais do alcance recebe `DialogClosed` no mesmo passo do movimento.
- **Morrer**: a morte por dano de monstro fecha o diálogo com `DialogClosed`.
- **Trocar de zona ou desconectar**: a entidade sai da zona e o diálogo é descartado sem mensagem. O diálogo não é gravado no banco.

## Registro de ações

`DialogActionRegistry` (`src/Valdren.Server/World/`) é um dicionário id → `DialogAction`, que recebe o contexto (`DialogActionContext`: a zona, a sessão e a entidade do NPC) e devolve se o diálogo fecha. `DialogActionRegistry.Default` cobre exatamente `DialogActionIds.All` (teste em `DialogActionRegistryTests`). Hoje só `fechar`.

Para criar uma ação (por exemplo ensinar skill na 4.3, aceitar missão na 6.2, curar na 8.2): acrescente o id em `DialogActionIds.All`, o manipulador em `DialogActionRegistry.Default`, e use o id no `action` de `data/dialogs.json`.

## Protocolo, versão 12

| Mensagem | Tag | Direção | Conteúdo |
| --- | --- | --- | --- |
| `InteractWithEntity` | 15 | cliente → servidor | `EntityId` |
| `ChooseDialogOption` | 16 | cliente → servidor | `ChoiceIndex`: índice na lista do último `DialogShown` |
| `DialogShown` | 124 | servidor → só o jogador | `NpcEntityId`, `NpcName`, `Text`, `Choices` (textos das escolhas visíveis); igualdade pelo conteúdo do array |
| `DialogClosed` | 125 | servidor → só o jogador | `NpcEntityId` |
| `DialogRejected` | 126 | servidor → só o jogador | `Reason` (`DialogRejectReason`) |

`DialogRejectReason : byte`: `Unknown = 0`, `InvalidTarget = 1`, `OutOfRange = 2`, `NoDialogOpen = 3`, `InvalidChoice = 4`. Nenhuma tag antiga mudou.

O `GameStep` repassa os dois pedidos ao `GameWorld`, que entrega à zona da sessão (como o `SelectTarget`). O cliente ainda ignora as mensagens novas: a janela de diálogo é a tarefa 6.4.

## Testes

- `tests/Valdren.Tests/DialogDataLoaderTests.cs`: carga de `dialogs.json` e `npcs.json` e cada recusa, com a mensagem exata.
- `tests/Valdren.Tests/DialogRulesTests.cs`: escolhas visíveis por nível e classe.
- `tests/Valdren.Tests/NpcDialogTests.cs`: NPC de ponto `npc` na zona; interagir perto, a exatamente 3 e longe; alvos inválidos; navegar entre nós; condição esconde a escolha e os índices seguem a lista visível; `fechar`; afastar-se fecha no passo do movimento; morte fecha; escolha sem diálogo e índice inexistente; NPC sem dano (ataque básico, skill `inimigo` e área) em zona não segura; `DialogShown` só para o próprio jogador.
- `tests/Valdren.Tests/DialogActionRegistryTests.cs`: o registro cobre exatamente `DialogActionIds.All`.
- `tests/Valdren.Tests/MessageCodecTests.cs`, `GameStepTests.cs`, `TharnDraftZonesTests.cs` e `WorldLoaderTests.cs`: tags e ida e volta das mensagens, o repasse do `GameStep`, a Capitã na Vila e as falhas de carga dos pontos `npc`.

## O que fica fora

- Janela de diálogo no cliente: tarefa 6.4 (hoje o NPC aparece como círculo verde com o nome e pode virar alvo).
- Missões e ações de missão: tarefa 6.2.
- NPCs que andam, loja e outras ações (ensinar skill, curar): tarefas seguintes, pelo registro de ações.
- Linha de visão para conversar e tempo máximo de conversa.
