# Formato dos dados do jogo (`data/*.json`)

Data: 2026-12-02

Status: formato da tarefa 3.1; aplica o item 9 do plano técnico (`docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`), **decidido**: o jogo é data-driven, com os dados em JSON em `data/`, um `record` C# por formato na biblioteca compartilhada e validação na carga.

Os arquivos ficam em `data/` na raiz do repositório e valem igual para o servidor e o cliente. O código fica em `src/Valdren.Shared/Data/`:

- `ClassData`, `MonsterData`, `MonsterBehavior`, `LevelData`, `SkillData` (com `SkillEffectData` e os enums `SkillTargetType`, `SkillEffectType`, `ModifiedStat` e `StatModifierMode`), `ItemData` (com `EquipmentData`, `ItemBonuses` e os enums `ItemType` e `EquipmentSlot`), `DialogNodeData` (com `DialogChoiceData`), `NpcData`, `QuestData` (com `QuestObjectiveData`, `QuestDropData` e os enums `QuestCategory` e `QuestObjectiveType`) e `AppearanceOptionData` (com o enum `AppearanceOption`): um `record` (ou enum) por formato. Os atributos da classe são dois `CharacterStats` (`src/Valdren.Shared/Stats/`). `DialogActionIds` lista as ações de diálogo conhecidas e `DialogRules.VisibleChoices` é a regra das escolhas visíveis.
- `GameData`: o conjunto carregado, com as coleções na ordem dos arquivos e consultas por id (comparação exata): `Classes`, `Monsters`, `Levels`, `Skills`, `Items`, `Dialogs`, `Npcs`, `Quests`, `Appearance`, `TryGetClass`, `IsClass`, `ClassDisplayName`, `TryGetMonster`, `TryGetSkill`, `TryGetItem`, `TryGetDialog`, `TryGetNpc`, `TryGetQuest`, `TryGetAppearance`, `IsAppearance(id, opção)`, `UnlockedSkills(classe, nível)`, `StartingSkillOf(classe)`, `IsStartingSkill(id)`, `InBarOrder(ids)`, e por nível: `ExperienceToNext`, `DeathLossPercent`.
- `GameDataLoader`: lê e valida; entrada por conteúdo (`Load`, nome do arquivo → texto) ou por pasta (`LoadDirectory`). Devolve um `GameDataLoadResult` com os dados ou com a lista completa de erros.
- `DataFileSpec` e `DataFieldSpec`: a especificação de cada arquivo (campos, tipos, obrigatórios, valores permitidos, referências).
- `DataError`: um erro, com arquivo, id (ou posição) e campo.

Só `System.Text.Json` (`JsonDocument`), que já vem no framework; nada de API do .NET 9 ou mais novo, porque a biblioteca compartilhada é `net8.0`.

## Envelope

Todo arquivo é um objeto com exatamente duas chaves:

```json
{
  "provisorio": true,
  "classes": [ ... ]
}
```

- `provisorio`: obrigatório e booleano. `true` marca que os valores do arquivo ainda podem mudar (nomes de trabalho, números de teste); hoje os nove arquivos estão com `true`.
- A coleção: uma lista de objetos, com a chave igual ao nome do arquivo sem extensão (`classes.json` → `classes`, `monsters.json` → `monsters`, `levels.json` → `levels`, `skills.json` → `skills`, `items.json` → `items`, `dialogs.json` → `dialogs`, `npcs.json` → `npcs`, `quests.json` → `quests`, `appearance.json` → `appearance`).

Os arquivos são carregados nesta ordem (`GameDataLoader.DefaultSpecs`): `classes`, `monsters`, `levels`, `skills`, `items`, `dialogs`, `npcs`, `quests`, `appearance` (cada um depois das coleções que ele referencia: `items` e `dialogs` depois de `classes`, `npcs` depois de `dialogs`, `quests` depois de `npcs`, `monsters` e `items`; `appearance` não referencia outra coleção e fica no fim). Como `dialogs` vem antes de `quests`, o `questId` das escolhas é conferido numa validação cruzada depois da carga das missões (seção de `data/quests.json`).

Qualquer outra chave no envelope é recusada.

## Convenção de nomes

- Nomes de campo em inglês, em camelCase (`minLevel`), como os identificadores do código.
- A chave `provisorio` e os valores de escolha (`behavior`, `basicAttack`, `targetType`, o `type`, o `attackType` e o `mode` dos efeitos, o `type` e o `slot` dos itens) ficam em português. O `stat` dos efeitos usa o nome do campo do atributo (`physicalAttack`, `stepDurationMs`).
- Todo elemento tem `id`, obrigatório e único na coleção, no formato `^[a-z0-9]+(-[a-z0-9]+)*$`: letras minúsculas sem acento, algarismos e hífen simples entre as partes, sem hífen no começo ou no fim (`coelho-de-chifre`). O id é fixo: é o que o servidor grava (por exemplo, a classe do personagem) e o que outros arquivos referenciam. Comparação sempre exata: `DK` não é `dk`.

## `data/classes.json`

As classes jogáveis, na ordem em que aparecem na tela de criação (a primeira vem marcada). Textos da tabela **decidida** de `docs/design/2026-11-30-base-do-jogo.md`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id; gravado no personagem. |
| `name` | texto | Não vazio. Nome de exibição ("DK" é nome de trabalho). |
| `role` | texto | Não vazio. Papel no grupo. |
| `weapon` | texto | Não vazio. Arma da classe. |
| `basicAttack` | texto | `fisico` ou `magico` (`AttackType.Physical`, `Magic`). Tipo do ataque básico: qual ataque da classe e qual defesa do alvo entram no dano (ver `docs/tecnico/combate.md`). |
| `description` | texto | Opcional; não vazio se presente (ausente é `null` em `ClassData.Description`). Texto curto da classe no painel da tela de criação de personagem (#157). Provisório: ver `docs/design/2026-12-03-valores-provisorios-criacao-de-personagem.md`. Vazio é recusado, por exemplo `classes.json: dk: description: texto vazio`. |
| `startingEquipment` | lista de referências | Opcional. Ids de `items.json` que o personagem novo já nasce vestindo, cada um no espaço do próprio `slot` (`ClassData.StartingEquipment`; ausente é nenhum). Lista não vazia e sem repetição. |
| `startingSkill` | referência | Opcional (#230). Id de `skills.json` da skill que o personagem novo já nasce sabendo, no espaço 1 da barra (`ClassData.StartingSkill`; ausente é `null`, nenhuma). Provisório: ver `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`. |
| `maxHp` / `maxHpPerLevel` | inteiro | Vida máxima no nível 1 (pelo menos 1) / ganho por nível (pelo menos 0). |
| `maxMp` / `maxMpPerLevel` | inteiro | Mana máxima no nível 1 (pelo menos 1) / ganho por nível (pelo menos 0). |
| `physicalAttack` / `physicalAttackPerLevel` | inteiro | Ataque físico (pelo menos 0) / ganho (pelo menos 0). |
| `magicAttack` / `magicAttackPerLevel` | inteiro | Ataque mágico (pelo menos 0) / ganho (pelo menos 0). |
| `physicalDefense` / `physicalDefensePerLevel` | inteiro | Defesa física (pelo menos 0) / ganho (pelo menos 0). |
| `magicDefense` / `magicDefensePerLevel` | inteiro | Defesa mágica (pelo menos 0) / ganho (pelo menos 0). |
| `attackIntervalMs` / `attackIntervalMsPerLevel` | inteiro | Intervalo do ataque básico em milissegundos (pelo menos 100) / ganho (pelo menos 0). |
| `attackRangeTiles` / `attackRangeTilesPerLevel` | inteiro | Alcance do ataque básico em tiles (pelo menos 1) / ganho (pelo menos 0). |
| `hpRegenTenths` / `hpRegenTenthsPerLevel` | inteiro | Regeneração de vida em **décimos de ponto por segundo** (`20` = 2,0/s; pelo menos 0) / ganho (pelo menos 0). |
| `mpRegenTenths` / `mpRegenTenthsPerLevel` | inteiro | Regeneração de mana em décimos de ponto por segundo (pelo menos 0) / ganho (pelo menos 0). |

Os 20 campos de atributos (tarefa 3.2) são todos obrigatórios. O valor no nível N é `nível 1 + ganho × (N − 1)`, calculado por `StatCalculator` (`src/Valdren.Shared/Stats/`), que vira um `CharacterStats` (`ClassData.Level1` e `ClassData.PerLevel`). O formato é plano porque o carregador só valida campos de primeiro nível. A regeneração fica em décimos para o ganho por nível ser inteiro, sem ponto flutuante. Os números são provisórios: ver `docs/design/2026-12-02-valores-provisorios-atributos.md`.

O campo `basicAttack` (tarefa 3.3) também é obrigatório. Hoje DK e Arqueiro são `fisico`, Mago e Healer `magico` (provisório: ver `docs/design/2026-12-02-valores-provisorios-combate.md`). Valor fora dos dois é recusado, por exemplo `classes.json: dk: basicAttack: valor 'misto' não é fisico nem magico`.

O campo `startingEquipment` (tarefa 5.2) é uma lista de referências para `items.json`. Além das regras de toda lista de referências (id existente, sem repetição, lista não vazia), a validação extra, feita depois de resolver as referências, exige:

- cada item do tipo `equipamento`: `classes.json: dk: startingEquipment[0]: item 'pedra' não é equipamento`;
- a classe nas `allowedClasses` do item: `classes.json: dk: startingEquipment[0]: a classe 'dk' não está nas classes permitidas do item 'cajado'`;
- `requiredLevel` 1: `classes.json: dk: startingEquipment[0]: item 'elmo-alto' exige o nível 3; o equipamento inicial precisa ser do nível 1`;
- no máximo um item por espaço: `classes.json: dk: startingEquipment[1]: item 'couraca' no espaço torso, já ocupado por 'gibao'`;
- nada na mão secundária quando a lista tem arma de duas mãos: `classes.json: dk: startingEquipment[0]: item 'escudo' na mao_secundaria com a arma de duas mãos 'montante'`.

Hoje as quatro classes têm `startingEquipment` (arma, e escudo no DK e no Healer, mais gibão, calças e botas); os itens são provisórios: ver `docs/design/2026-12-02-valores-provisorios-equipamento.md`. O uso na criação do personagem está em `docs/tecnico/equipamento.md`. Quem troca `items.json` por itens de teste precisa tirar o campo das classes reais, senão as referências quebram.

O campo `startingSkill` (#230) é uma referência para `skills.json`. Além da regra de toda referência (id existente, por exemplo `classes.json: dk: startingSkill: id 'sumida' não existe em skills.json`), a validação extra, feita depois de resolver as referências, exige:

- a skill da própria classe (`classId`): `classes.json: dk: startingSkill: a skill 'seta' é da classe 'mago'; a skill inicial precisa ser da classe 'dk'`;
- `requiredLevel` 1: `classes.json: dk: startingSkill: a skill 'golpe-alto' exige o nível 5; a skill inicial precisa ser do nível 1`;
- alvo `inimigo`: `classes.json: dk: startingSkill: a skill 'muralha' tem alvo proprio; a skill inicial precisa de alvo inimigo`;
- ao menos um efeito `dano`: `classes.json: dk: startingSkill: a skill 'rasteira' não tem efeito dano; a skill inicial precisa causar dano`.

Hoje: DK `talho-firme`, Arqueiro `flecha-certeira`, Mago `seta-de-brasa` e Healer `lampejo-do-cetro` (provisório). Consultas: `GameData.StartingSkillOf(classe)` e `GameData.IsStartingSkill(id)`. O uso na criação e na entrada está em `docs/tecnico/mestres-e-barra-de-skills.md`. Quem troca `skills.json` por skills de teste precisa tirar o campo das classes reais (como faz `TestSkills`), senão as referências quebram.

Hoje: `dk`, `arqueiro`, `mago`, `healer`. O servidor só aceita criar personagem com um desses ids (`InvalidClass` para o resto); o cliente monta a tela de criação e o nome da classe na lista de personagens a partir deste arquivo.

## `data/monsters.json`

Os monstros. Faixas e comportamentos da tabela de monstros **decidida** de `docs/design/2026-12-01-regiao-campos-de-tharn.md`; os números (tarefas 3.4 e 8.3) são provisórios: ver `docs/design/2026-12-02-valores-provisorios-monstros.md`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id; é o que o ponto `monstro` do `.tmj` referencia (ver `docs/tecnico/formato-de-zona.md`). |
| `name` | texto | Não vazio. Nome de exibição. |
| `minLevel` | inteiro | Pelo menos 1. |
| `maxLevel` | inteiro | Pelo menos `minLevel`. |
| `behavior` | texto | `passivo`, `defensivo` ou `agressivo` (`MonsterBehavior.Passive`, `Defensive`, `Aggressive`). |
| `basicAttack` | texto | `fisico` ou `magico`, como nas classes: qual ataque do monstro e qual defesa do jogador entram no dano. |
| `maxHp` / `maxHpPerLevel` | inteiro | Vida máxima no nível 1 (pelo menos 1) / ganho por nível (pelo menos 0). |
| `physicalAttack` / `physicalAttackPerLevel` | inteiro | Ataque físico (pelo menos 0) / ganho (pelo menos 0). |
| `magicAttack` / `magicAttackPerLevel` | inteiro | Ataque mágico (pelo menos 0) / ganho (pelo menos 0). |
| `physicalDefense` / `physicalDefensePerLevel` | inteiro | Defesa física (pelo menos 0) / ganho (pelo menos 0). |
| `magicDefense` / `magicDefensePerLevel` | inteiro | Defesa mágica (pelo menos 0) / ganho (pelo menos 0). |
| `attackIntervalMs` | inteiro | Intervalo do ataque básico em milissegundos (pelo menos 100); sem ganho por nível. |
| `attackRangeTiles` | inteiro | Alcance do ataque básico em tiles, Chebyshev (pelo menos 1); sem ganho por nível. |
| `stepDurationMs` | inteiro | Duração de um passo reto em milissegundos (pelo menos 50); a diagonal usa o fator da zona (1,4). |
| `perceptionRadiusTiles` | inteiro | Raio em que o agressivo percebe um jogador, em tiles, Chebyshev (pelo menos 0; os outros comportamentos não leem). |
| `chaseRadiusTiles` | inteiro | Distância máxima do ponto de surgimento até onde o monstro persegue ou foge, em tiles (pelo menos 1 e pelo menos `perceptionRadiusTiles`). |
| `respawnMs` | inteiro | Tempo entre a morte e o reaparecimento, em milissegundos (pelo menos 1000). |
| `experience` / `experiencePerLevel` | inteiro | Experiência dada no nível 1 / a mais por nível (pelo menos 0); é a base do abate, antes da redução por diferença de nível (ver `docs/tecnico/progressao.md`). |
| `boss` | booleano | **Opcional** (tarefa 6.2); ausente é `false` (`MonsterData.Boss`). Marca o chefe: só monstro com `boss: true` serve de alvo de objetivo `chefe` em `data/quests.json`. Valor que não é booleano: `monsters.json: saqueador: boss: esperado booleano (true ou false), veio texto`. |
| `skills` | lista de referências | **Opcional** (tarefa 8.3); ausente é nenhuma (`MonsterData.Skills` nulo, `SkillIds` vazia). Ids de `skills.json` que a IA usa, na ordem de preferência (ver `docs/tecnico/monstros.md`); cada um precisa ser **skill de monstro** (sem `classId`). Monstro que não é chefe só lista skill de alvo `inimigo`; os alvos `area_no_chao` e `proprio` são só de chefe (tarefa 8.7, ver `docs/tecnico/chefes.md`). |
| `minGroupSize` / `maxGroupSize` | inteiro | **Opcionais** (tarefa 8.3), os dois ou nenhum; ausentes, o monstro não tem tamanho de grupo. `minGroupSize` pelo menos 2; `maxGroupSize` pelo menos `minGroupSize`. É a faixa aceita para a `quantidade` dos pontos `monstro` deste monstro, conferida na montagem da zona (ver `docs/tecnico/formato-de-zona.md`). |
| `phases` | lista de objetos | **Opcional** (tarefa 8.7), só em monstro com `boss: true`; ausente é nenhuma (`MonsterData.Phases` nulo, `PhaseList` vazia). As fases do chefe (`BossPhaseData`), em ordem decrescente de vida (ver a tabela abaixo e `docs/tecnico/chefes.md`). |
| `drops` | lista de objetos | **Opcional** (#239); ausente é nenhuma (`MonsterData.Drops` nulo, `DropList` vazia). A tabela de loot do monstro (`MonsterDropData`), na ordem do sorteio: cada elegível do abate sorteia cada item (ver "Loot dos monstros" em `docs/tecnico/monstros.md`). Campos de cada item na tabela abaixo. |
| `appearance` | objeto | **Opcional** (#271): o desenho do monstro no cliente (`MonsterData.Appearance`, `MonsterAppearance`), boneco em camadas ou criatura em folha própria. Ausente: o cliente desenha o círculo de cor. Só o cliente usa; não passa pela rede. Regras abaixo. |

Cada fase de `phases` é um objeto com estes campos (nenhum outro):

| Campo | Tipo | Regra |
| --- | --- | --- |
| `hpPercent` | inteiro | Obrigatório, de 1 a 99, **estritamente decrescente** na lista. A fase dispara quando a vida chega a `hpPercent`% da máxima ou menos, uma vez por luta. |
| `summonMonsterId` | texto | Id de `monsters.json` de um monstro que **não** é chefe: o ajudante chamado. |
| `summonCount` | inteiro | De 1 a 4: quantos ajudantes. |
| `summonLevel` | inteiro | Nível dos ajudantes, dentro da faixa (`minLevel`–`maxLevel`) do monstro chamado. |
| `selfSkillId` | texto | Opcional. Skill da lista `skills` do próprio chefe, de alvo `proprio`, usada nele ao entrar na fase. |

`summonMonsterId`, `summonCount` e `summonLevel` vêm os três juntos ou nenhum; fase sem chamado e sem `selfSkillId` é recusada. O `selfSkillId` só tem o alvo conferido quando `skills.json` carregou.

Validações dos campos opcionais das tarefas 8.3 e 8.7, uma mensagem por caso:

- skill inexistente: `monsters.json: acolito-do-culto: skills[0]: id 'voo' não existe em skills.json` (lista vazia e id repetido como em toda lista de referências);
- skill de classe (validação extra, só quando `monsters.json` e `skills.json` não tiveram outros erros): `monsters.json: acolito-do-culto: skills[0]: a skill 'talho-firme' é da classe dk; monstro só usa skill sem classId`;
- skill de área ou de alvo próprio em monstro que não é chefe (mesma condição): `monsters.json: acolito-do-culto: skills[0]: a skill 'chuva-de-cinzas' tem alvo area_no_chao; só chefe usa skill de área ou de alvo proprio`;
- `minGroupSize` abaixo de 2: `monsters.json: lobo-das-colinas: minGroupSize: 1 é menor que o mínimo 2`;
- `maxGroupSize` menor que o mínimo: `monsters.json: lobo-das-colinas: maxGroupSize: 2 é menor que minGroupSize (3)`;
- só um dos dois: `monsters.json: lobo-das-colinas: minGroupSize: minGroupSize e maxGroupSize vêm juntos` (o campo da mensagem é o que veio);
- `phases` em monstro sem `boss: true`: `monsters.json: saqueador: phases: só monstro com boss true tem fases`;
- `phases` vazia ou que não é lista de objetos: `monsters.json: brask-o-meio-nome: phases: lista vazia` (como em toda lista de objetos);
- `hpPercent` fora de 1–99: `monsters.json: brask-o-meio-nome: phases[0].hpPercent: 0 é menor que o mínimo 1` e `… 100 é maior que o máximo 99`;
- fora de ordem: `monsters.json: brask-o-meio-nome: phases[1].hpPercent: 60 não é menor que o da fase anterior (50)`;
- chamado incompleto: `monsters.json: brask-o-meio-nome: phases[0]: summonMonsterId, summonCount e summonLevel vêm juntos`;
- ajudante inexistente ou chefe: `monsters.json: brask-o-meio-nome: phases[0].summonMonsterId: id 'lobo' não existe em monsters.json` e `… o monstro 'arauto-cinzento' é chefe; chefe não chama chefe`;
- `summonCount` fora de 1–4: `monsters.json: brask-o-meio-nome: phases[0].summonCount: 5 é maior que o máximo 4`;
- nível do ajudante fora da faixa: `monsters.json: brask-o-meio-nome: phases[0].summonLevel: nível 8 fora da faixa do monstro 'saqueador' (2 a 7)`;
- `selfSkillId` fora da lista ou sem alvo `proprio`: `monsters.json: brask-o-meio-nome: phases[0].selfSkillId: a skill 'chuva-de-cinzas' não está na lista skills do chefe` e `… a skill 'x' tem alvo inimigo; selfSkillId precisa de alvo proprio`;
- fase vazia: `monsters.json: brask-o-meio-nome: phases[0]: fase sem chamado nem selfSkillId`; campo a mais: `monsters.json: brask-o-meio-nome: phases[0].cor: campo desconhecido`.

Cada item de `drops` é um objeto com estes campos, todos obrigatórios (nenhum outro):

| Campo | Tipo | Regra |
| --- | --- | --- |
| `itemId` | texto | Id de `items.json` (conferido quando a coleção carregou), sem repetir no mesmo monstro. |
| `chancePercent` | inteiro | De 1 a 100: a chance de sair, antes do bônus de grupo da zona. |
| `quantity` | inteiro | De 1 ao `maxStack` do item (1 em item que não empilha): unidades entregues a cada sucesso. |

Validações de `drops`, uma mensagem por caso (citam o arquivo, o monstro e o campo):

- `drops` vazia ou que não é lista de objetos: `monsters.json: cavador-morto: drops: lista vazia` e `… drops: esperado lista de objetos, veio texto` (como em toda lista de objetos);
- item inexistente: `monsters.json: cavador-morto: drops[0].itemId: id 'ferro' não existe em items.json`; repetido: `… drops[1].itemId: item 'pedra' repetido em drops`;
- chance fora de 1–100: `monsters.json: cavador-morto: drops[0].chancePercent: 0 é menor que o mínimo 1` e `… 101 é maior que o máximo 100`;
- quantidade menor que 1 ou maior que a pilha: `monsters.json: cavador-morto: drops[0].quantity: 0 é menor que o mínimo 1` e `… 6 é maior que a pilha máxima 5 do item 'pedra'`;
- campo de outro tipo, ausente ou a mais: `… drops[0].chancePercent: esperado número inteiro, veio texto`, `… drops[0].quantity: campo obrigatório ausente` e `… drops[0].cor: campo desconhecido`.

**Campo `appearance`** (#271; valores provisórios em `docs/design/2026-12-04-valores-provisorios-sprites-dos-monstros.md`). Exatamente uma de duas formas:

```json
"appearance": {
  "body": "body/bodies/skeleton", "head": "head/heads/skeleton/adult",
  "pieces": [ { "piece": "torso/chainmail/male" }, { "piece": "weapon/ranged/crossbow" } ],
  "attack": "thrust"
}
```

```json
"appearance": { "creature": "lobo-1", "grayscale": true }
```

- **Em camadas** (humanoides e mortos-vivos): `body`, peça de corpo do catálogo `LpcPieces` (o esqueleto, o zumbi ou o corpo da aparência, `aparencia/corpo/<gênero>/<pele>`); `head`, peça de cabeça; `pieces`, opcional, as peças vestidas na ordem do arquivo, de baixo para cima, cada uma com `piece` e `modulate` como no `appearance.pieces` dos NPCs; `attack`, obrigatório, a animação do ataque básico e da skill: `slash`, `thrust`, `shoot` ou `spellcast`. Diferente dos NPCs, as peças **podem repetir o tipo** (camisa e gibão, os dois de torso), e não há cabelo nem variante feminina.
- **Criatura** (bichos e o golem): `creature`, id do catálogo `CreatureSheets` (`coelho`, `javali`, `lobo-1` a `lobo-6` e `golem`); `modulate`, opcional, cor `#RRGGBB`; `grayscale`, opcional, booleano (ausente é `false`): desenha em tons de cinza antes da cor.

Validações de `appearance`, uma mensagem por caso:

- campo fora das duas formas ou repetido: `monsters.json: saqueador: appearance.scale: campo desconhecido` e `… appearance.creature: campo repetido`;
- as duas formas juntas: `monsters.json: saqueador: appearance: use body e head ou creature, não as duas formas`; nenhuma: `… appearance: falta a forma: body e head, ou creature`;
- campo da outra forma: `… appearance.attack: só na forma em camadas (body e head)` e `… appearance.grayscale: só na forma de criatura (creature)`;
- `body` ou `head` ausente, fora do catálogo ou do tipo errado: `… appearance.head: campo obrigatório ausente`, `… appearance.body: peça 'body/bodies/troll' não existe no catálogo` e `… appearance.body: peça 'head/heads/skeleton/adult' é de cabeça, esperado corpo`;
- peça de `pieces` com as regras do `visual` de `items.json` (`… appearance.pieces[0].piece: peça 'x' não existe no catálogo`, `… appearance.pieces[0].modulate: esperado cor #RRGGBB, veio 'vermelho'`), sem corpo, cabeça ou cabelo: `… appearance.pieces[0].piece: peça de corpo não entra em pieces; use body` (cabeça: `use head`; cabelo: `o monstro não tem cabelo`);
- `attack` ausente ou fora da lista: `… appearance.attack: campo obrigatório ausente` e `… appearance.attack: valor 'bite' não é slash, thrust, shoot nem spellcast`;
- criatura fora do catálogo: `… appearance.creature: criatura 'dragao' não existe no catálogo`;
- `modulate` fora do formato: `… appearance.modulate: esperado cor #RRGGBB, veio '#12345'`; `grayscale` que não é booleano: `… appearance.grayscale: esperado booleano (true ou false), veio texto`.

A montagem do boneco é a de `MonsterLayers.Compose`; a escolha entre boneco, criatura e círculo, a animação do ataque e o golpe a distância ficam em `MonsterVisuals` (ver `docs/tecnico/boneco-em-camadas.md`). O cliente acha o monstro pelo nome que chega no `EntitySpawned` (`GameData.TryGetMonsterByName`); o protocolo não muda. Hoje os 14 monstros têm `appearance`: 4 criaturas (`coelho-de-chifre`, `javali-do-campo`, `lobo-das-colinas` e `guardiao-de-pedra`) e 10 em camadas.

Todos os campos são obrigatórios, menos `boss`, `skills`, `minGroupSize`, `maxGroupSize`, `phases`, `drops` e `appearance`. Hoje os chefes são `brask-o-meio-nome` (nível 5) e `arauto-cinzento` (nível 10), com `minLevel = maxLevel` e ganho por nível 0. O valor no nível N é `nível 1 + ganho × (N − 1)`, calculado por `MonsterData.StatsAt` (vida, ataques e defesas; intervalo e alcance não mudam com o nível), e a experiência por `MonsterData.ExperienceAt`. O monstro não tem mana nem regenera: o `CharacterStats` dele tem mana máxima 1 (o `Vitals` exige pelo menos 1) e regeneração 0, fixas no código, sem campo no JSON. A vida só volta quando o monstro volta ao ponto ou reaparece (ver `docs/tecnico/monstros.md`).

Hoje, os 8 monstros e os 2 chefes dos Campos de Tharn, nesta ordem: `coelho-de-chifre` (1–2, `passivo`), `javali-do-campo` (2–4, `defensivo`), `saqueador` (2–7, `agressivo`, grupo de 2 a 3), `saqueador-arqueiro` (4–7, alcance 5), `lobo-das-colinas` (5–7, grupo de 3 a 4), `morto-das-granjas` (6–8, passo 500), `acolito-do-culto` (7–10, ataque básico `magico`, skills `marca-da-fraqueza` e `lanca-de-cinza`), `guardiao-de-pedra` (8–10, passo 550, perseguição 6), `brask-o-meio-nome` (chefe, 5, perseguição 8, skill `furia-do-meio-nome`, fase de 50 %) e `arauto-cinzento` (chefe, 10, skill `chuva-de-cinzas`, fases de 66 % e 33 %). "Foge" e "anda em grupo" são comportamento do código (`docs/tecnico/monstros.md`), não campos deste arquivo; o grupo vem da `quantidade` do ponto no mapa, dentro de `minGroupSize`–`maxGroupSize` quando o monstro os tem. As outras diferenças de comportamento (atacar de longe, lento, resistente, perto do santuário) vêm só dos números.

Depois deles, os 4 monstros dos pontos de caça (#239, valores **provisórios** em `docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md`), os únicos com `drops`: `cavador-morto` (20–24) e `capataz-morto` (23–27), da Pedreira Velha; `cavaleiro-morto` (26–30, grupo de 3 a 4) e `besteiro-morto` (27–30, grupo de 2 a 3, alcance 5), da Guarnição Caída.

## `data/levels.json`

A curva de experiência (tarefa 3.5), um elemento por nível, do 1 ao 30. Os valores são provisórios: ver `docs/design/2026-12-02-valores-provisorios-progressao.md`. As regras de uso estão em `docs/tecnico/progressao.md`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id e, além disso, exatamente `nivel-<level>` (`nivel-1`, …, `nivel-30`). |
| `level` | inteiro | Pelo menos 1 e no máximo 30 (`StatCalculator.MaxLevel`). |
| `experienceToNext` | inteiro | Experiência para ir deste nível ao seguinte: pelo menos 1 do 1 ao 29 e **0** no 30 (teto). |
| `deathLossPercent` | inteiro | Porcentagem de `experienceToNext` perdida ao morrer neste nível, de 0 a 100. |

Todos os campos são obrigatórios. Depois que cada elemento passa pela especificação (`GameDataLoader.LevelsSpec`), o carregador confere a curva inteira; essas validações extras só rodam quando o arquivo não teve nenhum outro erro:

- `id` diferente de `nivel-<level>`: `levels.json: nivel-quatro: id: id 'nivel-quatro' diferente de 'nivel-4'`;
- nível acima de 30: `levels.json: nivel-31: level: 31 é maior que o máximo 30`;
- `experienceToNext` diferente de 0 no nível 30: `levels.json: nivel-30: experienceToNext: o nível 30 é o teto e precisa ter 0, veio 500`;
- `experienceToNext` 0 antes do 30: `levels.json: nivel-12: experienceToNext: 0 é menor que o mínimo 1 antes do nível 30`;
- `deathLossPercent` acima de 100: `levels.json: nivel-3: deathLossPercent: 101 é maior que o máximo 100`;
- nível repetido: `levels.json: levels: nível 5 repetido`;
- nível faltando: `levels.json: levels: falta o nível 7`;
- níveis fora de ordem (sem repetição): `levels.json: levels: os níveis precisam estar em ordem crescente`.

O `GameData` guarda a curva em `Levels` (ordem do arquivo) e responde `ExperienceToNext(nível)` e `DeathLossPercent(nível)` (0 para nível fora da curva). Quem monta o `GameData` à mão (testes) pode deixar a curva vazia (parâmetro opcional): com ela a experiência nunca muda, sem ganho nem perda. É só para testes; o carregador sempre exige `levels.json`.

## `data/skills.json`

As skills (tarefa 4.1). O formato e o comportamento de cada tipo estão aqui e em `docs/tecnico/skills.md`; os números e as fórmulas são provisórios: ver `docs/design/2026-12-02-valores-provisorios-skills.md`. Hoje: 16 skills, as 12 da tarefa 4.2 (níveis 1, 5 e 10 das quatro classes; desde a #230, o `lampejo-do-cetro` do Healer é do nível 1; valores em `docs/design/2026-12-02-valores-provisorios-skills.md` e `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`) e, no fim do arquivo, as 4 skills de monstro: as 2 da tarefa 8.3 (`marca-da-fraqueza` e `lanca-de-cinza`, do Acólito do culto; valores em `docs/design/2026-12-02-valores-provisorios-monstros.md`) e as 2 dos chefes da tarefa 8.7 (`furia-do-meio-nome`, do Brask, e `chuva-de-cinzas`, do Arauto Cinzento; valores em `docs/design/2026-12-02-valores-provisorios-chefes.md`). As skills de teste ficam em `tests/Valdren.Tests/GameData/skills-de-teste/skills.json` e nunca aparecem no jogo.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id; é o que o cliente manda no `UseSkill`. |
| `name` / `description` | texto | Não vazios. |
| `classId` | referência | **Opcional** desde a tarefa 8.3. Presente, id de `classes.json` (campo do tipo referência). Ausente, é **skill de monstro** (`SkillData.ClassId` nulo, `IsMonsterSkill`): nunca é liberada nem ensinada a jogador e só serve à lista `skills` de `monsters.json`; alvo `inimigo`, `area_no_chao` ou `proprio` (nunca `aliado`) e `manaCost` 0. |
| `requiredLevel` | inteiro | De 1 a 30 (`StatCalculator.MaxLevel`). Obrigatório também na skill de monstro, que não o lê (use 1). |
| `manaCost` | inteiro | Pelo menos 0. Mana gasta por uso. |
| `cooldownMs` | inteiro | Pelo menos 0. Recarga em milissegundos, contada a partir do uso. |
| `rangeTiles` | inteiro | Pelo menos 0; **exatamente 0** em `proprio` e **pelo menos 1** nos outros tipos. Alcance em tiles, Chebyshev. |
| `targetType` | texto | `proprio`, `aliado`, `inimigo` ou `area_no_chao` (`SkillTargetType.Self`, `Ally`, `Enemy`, `GroundArea`). |
| `areaRadiusTiles` | inteiro | Pelo menos 0; **pelo menos 1** em `area_no_chao` e **exatamente 0** nos outros. Raio da área em tiles, Chebyshev. |
| `effects` | lista de objetos | Não vazia; cada objeto é um efeito, conferido pelo tipo (abaixo). Aplicados em ordem. |

Cada efeito tem `type` (`dano`, `cura`, `buff` ou `debuff`, `SkillEffectType.Damage`, `Heal`, `Buff`, `Debuff`) e só os campos do tipo, todos obrigatórios:

| Tipo | Campos |
| --- | --- |
| `dano` | `attackType` (`fisico` ou `magico`), `power` (pelo menos 0), `attackPercent` (pelo menos 0). |
| `cura` | `power` (pelo menos 0), `attackPercent` (pelo menos 0), com `power + attackPercent` pelo menos 1. |
| `buff` / `debuff` | `stat` (um de `maxHp`, `maxMp`, `physicalAttack`, `magicAttack`, `physicalDefense`, `magicDefense`, `attackIntervalMs`, `attackRangeTiles`, `hpRegenTenths`, `mpRegenTenths`, `stepDurationMs`), `mode` (`valor` ou `porcentagem`), `value` (inteiro diferente de 0; em `porcentagem`, pelo menos −100), `durationMs` (pelo menos 100). |

Compatibilidade com o alvo: `proprio` e `aliado` só aceitam `cura` e `buff`; `inimigo` e `area_no_chao` só aceitam `dano` e `debuff`. Lentidão é um `debuff` em `stepDurationMs` com valor positivo.

O campo `effects` usa o tipo de campo `DataFieldKind.ObjectList` (lista não vazia de objetos), validado de forma genérica; a forma de cada efeito, o teto do nível e as regras de alcance e raio por tipo de alvo são uma validação extra das skills, em código (como a da curva de níveis), que só usa os campos que já passaram pela especificação. As mensagens trazem o caminho do efeito no campo:

- nível acima de 30: `skills.json: golpe: requiredLevel: 31 é maior que o máximo 30`;
- `effects` vazio: `skills.json: golpe: effects: lista vazia`; que não é lista de objetos: `skills.json: golpe: effects: esperado lista de objetos, veio texto em [0]`;
- alcance: `skills.json: golpe: rangeTiles: o alvo proprio precisa de alcance 0, veio 2` e `skills.json: golpe: rangeTiles: o alvo inimigo precisa de alcance pelo menos 1, veio 0`;
- raio: `skills.json: golpe: areaRadiusTiles: o alvo area_no_chao precisa de raio pelo menos 1, veio 0` e `skills.json: golpe: areaRadiusTiles: só o alvo area_no_chao tem raio; o alvo inimigo precisa de 0, veio 2`;
- tipo de efeito: `skills.json: golpe: effects[0].type: valor 'veneno' não é dano, cura, buff nem debuff` (ou `campo obrigatório ausente`);
- campo do efeito ausente ou que não é do tipo: `skills.json: golpe: effects[0].attackPercent: campo obrigatório ausente` e `skills.json: golpe: effects[0].stat: campo desconhecido`;
- valor fora dos permitidos: `skills.json: golpe: effects[1].stat: valor 'sorte' não é maxHp, …, mpRegenTenths nem stepDurationMs`;
- `value` 0: `skills.json: golpe: effects[0].value: 0 não muda o atributo`; porcentagem abaixo de −100: `skills.json: golpe: effects[0].value: -101 é menor que o mínimo -100 em porcentagem`;
- `durationMs` abaixo de 100: `skills.json: golpe: effects[0].durationMs: 99 é menor que o mínimo 100`;
- cura sem quantidade: `skills.json: golpe: effects[0]: power + attackPercent precisa ser pelo menos 1, veio 0`;
- efeito incompatível com o alvo: `skills.json: cura-teste: effects[0].type: efeito 'dano' não serve para o alvo aliado`;
- skill de monstro (sem `classId`) com o alvo `aliado` (aceita `inimigo`, `area_no_chao` e `proprio` desde a tarefa 8.7; área e próprio só servem a chefe, conferido em `monsters.json`): `skills.json: x: targetType: skill de monstro (sem classId) só aceita os alvos inimigo, area_no_chao e proprio, veio aliado`;
- skill de monstro com mana (monstro não tem mana): `skills.json: x: manaCost: skill de monstro (sem classId) precisa de manaCost 0, veio 5`.

O `GameData` guarda as skills em `Skills` (ordem do arquivo) e responde `TryGetSkill(id)`, `UnlockedSkills(classe, nível)` (as skills da classe com `requiredLevel` até o nível, na ordem do arquivo, nunca as de monstro, nem para classe nula: **liberadas**, não conhecidas; desde a tarefa 4.3 o personagem só usa a que aprendeu com o mestre, ver `docs/tecnico/mestres-e-barra-de-skills.md`) e `InBarOrder(ids)` (a ordem da barra: desde a #230, primeiro as que são skill inicial de alguma classe, depois `requiredLevel`, empate pela ordem do arquivo). Quem monta o `GameData` à mão (testes) pode deixar as skills vazias (parâmetro opcional).

## `data/items.json`

Os itens (tarefa 5.1). O uso no inventário está em `docs/tecnico/inventario.md`; os itens de exemplo são provisórios: ver `docs/design/2026-12-02-valores-provisorios-itens.md`. Hoje: 102 itens, 87 equipamentos, 13 itens de missão (desde a cadeia única da #222) e 2 consumíveis (`tonico-de-cicatriz` e `infusao-de-vigilia`, desde a #233, ver `docs/design/2026-12-04-valores-provisorios-barra-de-acao.md`) (a `carta-de-brask` entrou na tarefa 8.4b, ver `docs/design/2026-12-02-valores-provisorios-missoes-ato-2.md`; os dois últimos, `sinal-do-culto` e `fragmento-de-metal-escuro`, na tarefa 8.4c, ver `docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md`). As calças e as botas entraram na tarefa 5.2, para o set inicial; ver `docs/design/2026-12-02-valores-provisorios-equipamento.md`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id; é o que o banco grava no inventário (`CharacterItems.ItemId`). |
| `name` | texto | Não vazio. |
| `type` | texto | `equipamento`, `missao`, `consumivel` ou `moeda` (`ItemType.Equipment`, `Quest`, `Consumable`, `Currency`; o consumível desde a #233, a moeda desde a #237). `moeda` é o tipo do item `ouro`, sem campo próprio: os de equipamento e de consumível são recusados nele. |
| `stackable` | booleano | Obrigatório. Equipamento nunca empilha. |
| `maxStack` | inteiro | Pelo menos 1; **exatamente 1** quando `stackable` é `false` e **pelo menos 2** quando é `true`. |
| `slot` | texto | Só em `equipamento` (obrigatório nele): `mao_principal`, `mao_secundaria`, `elmo`, `torso`, `perna`, `luva`, `bota` ou `capa` (`EquipmentSlot`, na ordem do design). |
| `allowedClasses` | lista de referências | Só em `equipamento` (obrigatório): ids de `classes.json`, lista não vazia e sem repetição. |
| `requiredLevel` | inteiro | Só em `equipamento` (obrigatório): de 1 a 30 (`StatCalculator.MaxLevel`). |
| `twoHanded` | booleano | Só em `equipamento` (obrigatório): `true` só com `slot` `mao_principal`. |
| `bonuses` | objeto | Só em `equipamento` (obrigatório, pode ser `{}`): chaves entre `maxHp`, `maxMp`, `physicalAttack`, `magicAttack`, `physicalDefense` e `magicDefense`, valores inteiros diferentes de 0 (negativo vale); chave ausente vale 0. |
| `visual` | objeto | Só em `equipamento`, **opcional** (ausente: a peça não aparece no boneco). Chaves: `piece` (texto, obrigatória), id de uma peça do catálogo `LpcPieces` (a pasta da peça relativa a `client/assets/provisorio/lpc/`, por exemplo `torso/armour/leather/male`), do tipo aceito no `slot` do item; `modulate` (texto, opcional), cor `#RRGGBB` multiplicada na peça. Vira `EquipmentData.Visual` (`ItemVisual`). Ver `docs/tecnico/boneco-em-camadas.md`. |
| `restoreHp` | inteiro | Só em `consumivel` (obrigatório): vida restaurada por uso, pelo menos 0. Vira `ConsumableData.RestoreHp`. |
| `restoreMp` | inteiro | Só em `consumivel` (obrigatório): mana restaurada por uso, pelo menos 0; `restoreHp + restoreMp` precisa ser pelo menos 1. Vira `ConsumableData.RestoreMp`. |
| `cooldownMs` | inteiro | Só em `consumivel` (obrigatório): recarga do item depois de usado, em milissegundos, pelo menos 0. Vira `ConsumableData.CooldownMs`. |

Tipo de peça aceito em cada espaço: `mao_principal` arma, `mao_secundaria` escudo, `elmo` elmo, `torso` torso, `perna` perna (calça), `luva` luva, `bota` bota, `capa` capa.

Os campos `slot` a `cooldownMs` são opcionais na especificação (`GameDataLoader.ItemsSpec`) porque dependem do tipo; a validação extra dos itens (só com os campos que já passaram pela especificação) cobra as regras por tipo. Mensagens:

- campo de consumível fora do tipo (#233): `items.json: x: restoreHp: só consumível restaura vida`, `restoreMp: só consumível restaura mana` e `cooldownMs: só consumível tem recarga`;
- campo de consumível ausente: `items.json: x: cooldownMs: campo obrigatório ausente em consumível` (vale para os três);
- consumível que não restaura nada: `items.json: x: restoreHp: restoreHp + restoreMp precisa ser pelo menos 1, veio 0`;
- campo de equipamento num consumível: a mesma mensagem do item de missão (por exemplo `items.json: x: slot: só equipamento tem espaço`);
- campo de equipamento num item `missao`: `items.json: carta-x: slot: só equipamento tem espaço`, `allowedClasses: só equipamento tem classes permitidas`, `requiredLevel: só equipamento tem nível exigido`, `twoHanded: só equipamento tem duas mãos` e `bonuses: só equipamento tem bônus`;
- campo de equipamento ausente: `items.json: espada-x: slot: campo obrigatório ausente em equipamento` (vale para os cinco);
- equipamento empilhável: `items.json: espada-x: stackable: equipamento não empilha`;
- pilha: `items.json: pedra-x: maxStack: item que não empilha precisa de maxStack 1, veio 5` e `items.json: pedra-x: maxStack: item que empilha precisa de maxStack pelo menos 2, veio 1`;
- duas mãos fora da mão principal: `items.json: escudo-x: twoHanded: só a mão principal pode ser de duas mãos, veio mao_secundaria`;
- nível acima de 30: `items.json: espada-x: requiredLevel: 31 é maior que o máximo 30`;
- classes: `items.json: espada-x: allowedClasses[1]: id 'guerreiro' não existe em classes.json`, `items.json: espada-x: allowedClasses: lista vazia`, `items.json: espada-x: allowedClasses[2]: id 'dk' repetido`, `allowedClasses: esperado lista de ids, veio texto` e `allowedClasses[1]: esperado texto, veio número`;
- bônus: `items.json: espada-x: bonuses.sorte: campo desconhecido`, `bonuses.physicalAttack: 0 não muda o atributo`, `bonuses.maxHp: esperado número inteiro, veio texto`, `bonuses.maxHp: campo repetido` e `bonuses: esperado objeto, veio lista`;
- visual: `items.json: carta-x: visual: só equipamento tem visual`, `items.json: espada-x: visual: esperado objeto, veio lista`, `visual.piece: campo obrigatório ausente`, `visual.piece: peça 'x/y' não existe no catálogo`, `visual.piece: peça 'cape/solid' é de capa, o item é de mao_principal`, `visual.piece: esperado texto, veio número`, `visual.piece: texto vazio`, `visual.modulate: esperado cor #RRGGBB, veio 'azul'` (ou `veio número`), `visual.cor: campo desconhecido` e `visual.piece: campo repetido`.

O `GameData` guarda os itens em `Items` (ordem do arquivo) e responde `TryGetItem(id)`. Os bônus dos itens equipados são somados aos atributos pelo `Equipment.TotalBonuses` (tarefa 5.2, ver `docs/tecnico/equipamento.md`). Quem monta o `GameData` à mão (testes) pode deixar os itens vazios (parâmetro opcional).

## `data/dialogs.json`

Os nós de diálogo dos NPCs (tarefa 6.1). Um elemento por **nó**: a fala do NPC e as escolhas do jogador. O comportamento (quando abre, quando fecha, o que cada ação faz) fica no código, ligado pelo id (decisão 9 do plano técnico); ver `docs/tecnico/npcs-e-dialogos.md`. Hoje o arquivo tem os três nós provisórios da Capitã Mareth Ivenn (`docs/design/2026-12-02-valores-provisorios-npcs-e-dialogos.md`) e um nó por mestre de classe (`docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md`).

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Id do nó, na convenção. |
| `text` | texto | Fala do NPC, não vazia. |
| `choices` | lista de objetos | Não vazia; cada objeto é uma escolha (abaixo), na ordem em que aparece. |

Cada escolha:

| Campo | Tipo | Regra |
| --- | --- | --- |
| `text` | texto | Obrigatório, não vazio. |
| `next` | texto | Id de outro nó de `dialogs.json` (ciclos são permitidos, como o "Voltar."). |
| `action` | texto | Id de ação conhecida: `fechar`, `ensinar-skill`, `aceitar_missao`, `entregar_missao` ou `curar` (`DialogActionIds.All`; `curar` desde a tarefa 8.2). |
| `minLevel` | inteiro | Opcional, de 1 a 30: a escolha só aparece a partir desse nível. |
| `classId` | texto | Opcional, id de `classes.json`: a escolha só aparece para essa classe. |
| `skillId` | texto | Só com `action` `ensinar-skill`, e obrigatório nela: id de `skills.json`, a skill que o mestre ensina. |
| `questId` | texto | Só com `action` `aceitar_missao` ou `entregar_missao`, e obrigatório nelas: id de `quests.json`, a missão aceita ou entregue (tarefa 6.2). |

Exatamente um de `next` ou `action`. A escolha com `minLevel`, `classId` ou `questId` é **com condição** (a de missão só aparece quando a missão cabe, ver `docs/tecnico/missoes.md`); todo nó precisa de pelo menos uma escolha **sem condição**, para o jogador sempre ter como sair. A validação extra (`ValidateDialogs`) roda depois da especificação; mensagens, uma por caso:

- `next` inexistente: `dialogs.json: a: choices[0].next: id 'sumido' não existe em dialogs.json`;
- `action` desconhecida: `dialogs.json: a: choices[0].action: valor 'vender' não é fechar, ensinar-skill, aceitar_missao, entregar_missao nem curar`;
- `aceitar_missao` ou `entregar_missao` sem `questId`: `dialogs.json: a: choices[0].questId: a ação aceitar_missao precisa de questId`;
- `questId` com outra ação ou com `next`: `dialogs.json: a: choices[0].questId: questId só vale com as ações aceitar_missao e entregar_missao`;
- `questId` inexistente (conferido depois da carga de `quests.json`, só quando os dois arquivos não tiveram outros erros): `dialogs.json: a: choices[0].questId: id 'sumida' não existe em quests.json`;
- `ensinar-skill` sem `skillId`: `dialogs.json: a: choices[0].skillId: a ação ensinar-skill precisa de skillId`;
- `skillId` com outra ação ou com `next`: `dialogs.json: a: choices[0].skillId: skillId só vale com a ação ensinar-skill`;
- `skillId` inexistente: `dialogs.json: a: choices[0].skillId: id 'golpe-sumido' não existe em skills.json`;
- `skillId` que não é texto: `dialogs.json: a: choices[0].skillId: esperado texto, veio número`;
- `next` e `action` juntos: `dialogs.json: a: choices[0]: a escolha precisa de next ou action, não dos dois`;
- nenhum dos dois: `dialogs.json: a: choices[0]: a escolha precisa de next ou action`;
- `minLevel` fora de 1 a 30: `dialogs.json: a: choices[0].minLevel: 0 é menor que o mínimo 1` e `31 é maior que o máximo 30`;
- `classId` inexistente: `dialogs.json: a: choices[0].classId: id 'paladino' não existe em classes.json`;
- `text` vazio ou ausente: `dialogs.json: a: choices[0].text: texto vazio` e `campo obrigatório ausente`;
- campo desconhecido ou repetido na escolha: `dialogs.json: a: choices[0].cor: campo desconhecido` (`campo repetido`);
- nó sem escolha sem condição: `dialogs.json: a: choices: o nó precisa de pelo menos uma escolha sem condição`;
- `choices` vazia: `dialogs.json: a: choices: lista vazia`.

O `GameData` guarda os nós em `Dialogs` (ordem do arquivo) e responde `TryGetDialog(id)`. As escolhas visíveis para um personagem saem de `DialogRules.VisibleChoices(nó, nível, classe, missões)`: `minLevel` até o nível e `classId` igual à classe (comparação exata), na ordem do arquivo, com o índice original de cada uma; a escolha com `questId` só aparece com o contexto das missões (`QuestChoiceContext`: os dados, o estado das missões do personagem e o NPC do diálogo) e quando a missão cabe (`QuestRules.CanOfferAccept` e `CanOfferDeliver`).

## `data/npcs.json`

Os NPCs (tarefa 6.1). A posição vem dos pontos `npc` das zonas (`docs/tecnico/formato-de-zona.md`); aqui ficam só o nome e o diálogo.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Id do NPC, na convenção; é o `id` do ponto `npc`. |
| `name` | texto | Nome de exibição, não vazio (vai no `EntitySpawned` e no `DialogShown`). |
| `dialog` | referência | Id do nó inicial em `dialogs.json`, por exemplo `npcs.json: ferreira: dialog: id 'sumido' não existe em dialogs.json`. |
| `kind` | texto | **Opcional** (tarefa 6.5): `pessoa` ou `quadro` (`NpcKind.Person`, `NoticeBoard`; lista em `GameDataLoader.NpcKindNames`); ausente é `pessoa`. Valor desconhecido: `npcs.json: aviso: kind: valor 'placa' não é pessoa nem quadro`; de outro tipo: `npcs.json: aviso: kind: esperado texto, veio número`. Fica só nos dados e no `NpcData.Kind`: na rede todo NPC continua `EntityKind.Npc`. |
| `appearance` | objeto | **Opcional** (#221), só em NPC `pessoa`: a aparência do boneco em camadas no cliente (`NpcData.Appearance`, `NpcAppearance`). Ausente: o cliente desenha o círculo verde. Regras abaixo. |

Missão dada por um NPC `quadro` precisa ser `repetivel` (ver `data/quests.json` abaixo).

**Campo `appearance`.** Formato (valores provisórios em `docs/design/2026-12-03-valores-provisorios-aparencia-dos-npcs.md`):

```json
"appearance": {
  "gender": "feminino", "skinTone": "pele-morena", "hairstyle": "penteado-chanel", "hairColor": "cabelo-castanho-escuro",
  "pieces": [ { "piece": "torso/chainmail/male", "modulate": "#9098a0" }, { "piece": "weapon/sword/arming" } ]
}
```

- Só em NPC `pessoa`: `npcs.json: quadro-de-avisos-tharn: appearance: quadro não tem aparência`.
- Só as chaves `gender`, `skinTone`, `hairstyle`, `hairColor` e `pieces`, sem repetir: `npcs.json: bram: appearance.eyes: campo desconhecido`, `npcs.json: bram: appearance.gender: campo repetido`.
- As quatro chaves do look são obrigatórias (`npcs.json: bram: appearance.hairColor: campo obrigatório ausente`), texto, e com id de `appearance.json` na opção certa (`genero`, `pele`, `penteado`, `cor-do-cabelo`), com comparação exata: `npcs.json: bram: appearance.gender: id 'pele-clara' não existe em appearance.json como genero`. A conferência só é feita quando `appearance.json` carregou sem erros (com erro nele, o erro dele basta); sem a coleção nas especificações, a aparência é recusada: `npcs.json: bram: appearance: appearance.json não foi carregado; sem ele a aparência não pode ser conferida`.
- `pieces` é opcional (ausente = nenhuma peça); se vier, é uma lista de objetos (`appearance.pieces: esperado lista de objetos, veio objeto`; `appearance.pieces[0]: esperado objeto, veio texto`). Cada objeto segue as regras do `visual` de `items.json` (só `piece`, obrigatória e do catálogo `LpcPieces`, e `modulate` opcional em `#RRGGBB`), com o caminho do elemento: `npcs.json: bram: appearance.pieces[2].piece: peça 'x' não existe no catálogo`, `npcs.json: bram: appearance.pieces[0].modulate: esperado cor #RRGGBB, veio '9098a0'`.
- Peça de corpo, cabeça ou cabelo não entra em `pieces`: `appearance.pieces[0].piece: peça de corpo não entra em pieces; use gender e skinTone` (cabeça igual; cabelo: `use hairstyle e hairColor`).
- Uma peça por tipo: `appearance.pieces[2].piece: já há peça de torso`.
- Peça de variante feminina (`.../female`, `.../thin`) é aceita, mas o recomendado é usar a variante `male`, como nos itens: a montagem troca sozinha no corpo feminino.

A montagem é a de `CharacterLayers.ComposeNpc` (ver `docs/tecnico/boneco-em-camadas.md`). O cliente acha o NPC pelo nome que chega no `EntitySpawned` (`GameData.TryGetNpcByName`, comparação exata, o primeiro com nomes repetidos); o protocolo não muda.

Hoje o arquivo tem a Capitã Mareth Ivenn (`mareth-ivenn`, nó inicial `mareth-boas-vindas`), os quatro mestres de classe e o quadro de avisos da Vila de Tharn (`quadro-de-avisos-tharn`, "Quadro de avisos", `kind: "quadro"`, nó inicial `quadro-tharn-avisos`; valores provisórios em `docs/design/2026-12-02-valores-provisorios-quadro-de-avisos.md`). O `GameData` guarda os NPCs em `Npcs` (ordem do arquivo) e responde `TryGetNpc(id)` e `TryGetNpcByName(nome)`. Quem monta o `GameData` à mão (testes) pode deixar os nós e os NPCs vazios (parâmetros opcionais).

## `data/quests.json`

As missões (tarefa 6.2). As regras de jogo (aceitar, entregar, abandonar, avanço dos objetivos, coleta, marcadores, protocolo e gravação) estão em `docs/tecnico/missoes.md`; os cinco tipos de objetivo são **decididos** em `docs/design/2026-12-01-regiao-campos-de-tharn.md`. Desde a #222 o arquivo tem uma cadeia única de 19 missões provisórias, todas `principal`, cada uma exigindo a anterior por `requiredQuests` (a primeira, `chegada-a-tharn`, sem pré-requisito), nesta ordem: `chegada-a-tharn`, `coelhos-dos-pastos`, `erva-para-o-templo`, `a-carroca-roubada`, `ferro-e-pedra` (ato 1); `olhos-sobre-o-vau`, `juncos-do-vau`, `ferro-roubado`, `o-acampamento-do-vau`, `o-meio-nome`, `as-marcas-da-carta` (ato 2); `a-insignia-do-vigia`, `o-sinal-nas-colinas`, `espigas-das-granjas`, `a-casa-da-granja-norte`, `os-mortos-das-granjas`, `o-rastro-ate-a-mata`, `pedra-que-anda` e `o-arauto-cinzento` (ato 3). A `o-meio-nome` tem o primeiro objetivo `chefe` real; a `ferro-e-pedra` dá o set do nível 5 e a `o-arauto-cinzento` o set e a arma do nível 10 da classe. Valores em `docs/design/2026-12-03-valores-provisorios-cadeia-principal.md` (a origem de cada missão está nos documentos dos atos 1, 2 e 3, das secundárias e do quadro de avisos, de 2026-12-02). O formato continua aceitando as três categorias (`principal`, `secundaria`, `repetivel`) e o quadro de avisos, que hoje não dá nenhuma missão; os dados de teste cobrem as três. As missões de teste ficam em `tests/Valdren.Tests/GameData/missoes-de-teste/` e nunca aparecem no jogo.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id; é o que o banco grava (`CharacterQuests.QuestId`) e o `questId` das escolhas referencia. |
| `name` | texto | Não vazio. |
| `category` | texto | `principal`, `secundaria` ou `repetivel` (`QuestCategory.Main`, `Side`, `Repeatable`). Só a `repetivel` pode ser aceita de novo depois de entregue. Regra de repetição **provisória** (6.5): a `repetivel` pode ser aceita de novo assim que entregue, sem limite diário nem semanal, quantas vezes quiser (ver `docs/tecnico/missoes.md`). |
| `offerText` / `progressText` / `completionText` | texto | Não vazios: oferta, andamento e conclusão (campos de primeiro nível porque o carregador valida campos de primeiro nível). |
| `giverNpcId` / `receiverNpcId` | referência | Ids de `npcs.json`: quem dá e quem recebe. |
| `minLevel` | inteiro | Obrigatório, de 1 a 30. |
| `requiredQuests` | lista de referências | Opcional: ids de `quests.json` que precisam estar concluídos; lista não vazia, sem repetição, sem a própria missão e sem ciclo. |
| `objectives` | lista de objetos | Não vazia; cada objeto é um objetivo, conferido pelo tipo (abaixo). |
| `rewards` | objeto | **Opcional** (tarefa 6.3); ausente é sem recompensa (`QuestData.RewardsOrNone`). Recompensa dada na entrega (regras em `docs/tecnico/missoes.md`): `experience` opcional (inteiro 0 ou mais; ausente é 0) e `items` opcional (lista não vazia de `{ "itemId", "quantity", "classId" }`: `itemId` obrigatório, id de `items.json` de qualquer tipo (item `missao` permitido desde a #131, decisão do dono em 2026-12-02), sem repetir na lista; `quantity` obrigatório, pelo menos 1; `classId` opcional (tarefa 8.4a), id de `classes.json` e, num equipamento, uma das `allowedClasses` do item: o item só entra para personagem dessa classe; ausente é para toda classe, `QuestRewardItemData.ClassId` nulo). Só esses campos. |

Cada objetivo tem `type` e só os campos do tipo, todos obrigatórios salvo onde dito:

| `type` | Campos |
| --- | --- |
| `falar` (`QuestObjectiveType.Talk`) | `npcId` (id de `npcs.json`). |
| `derrotar` (`Defeat`) | `monsterId` (id de `monsters.json`), `count` (pelo menos 1). |
| `coletar` (`Collect`) | `itemId` (id de `items.json`, do tipo `missao`), `count` (pelo menos 1), `drops` opcional: lista não vazia de `{ "monsterId", "chancePercent" }` (monstro existente, sem repetir monstro na lista, chance de 1 a 100). |
| `ir_ate` (`GoTo`) | `localId` (texto na convenção de id; a existência num ponto `local` é conferida pelo servidor ao carregar as zonas, ver `docs/tecnico/formato-de-zona.md`). |
| `chefe` (`Boss`) | `monsterId` (id de `monsters.json` de um monstro com `boss: true`). Conta 1 abate. |

`falar`, `ir_ate` e `chefe` pedem 1 (`QuestObjectiveData.Count` é 1 neles). O mesmo `itemId` de `coletar` só pode aparecer em uma missão (deixa abandonar e entregar sem ambiguidade), com uma exceção estreita para o encadeamento (#131): o par de missões A (a que coleta primeiro) e B (a outra) com o mesmo item é aceito quando B tem A em `requiredQuests` (pré-requisito direto), A não é `repetivel` e A tem o item em `rewards.items` sem `classId`. Assim A e B nunca ficam ativas ao mesmo tempo (B só é aceita com A concluída, e A não volta a ser ativa), e abandonar e entregar continuam sem ambiguidade. Item coletado em mais de duas missões precisa formar uma cadeia em que cada missão, menos a primeira, cumpre as três condições com a anterior. A conferência independe da ordem das missões no arquivo. Hoje o único caso real é a `carta-de-brask`, coletada pela `o-meio-nome` e pela `as-marcas-da-carta`. A validação extra (`ValidateQuests`) roda depois da especificação e das referências; as mensagens trazem o caminho do objetivo no campo:

- categoria desconhecida: `quests.json: q: category: valor 'diaria' não é principal, secundaria nem repetivel`;
- nível acima de 30: `quests.json: q: minLevel: 31 é maior que o máximo 30`;
- NPC inexistente: `quests.json: q: giverNpcId: id 'sumido' não existe em npcs.json`;
- missão não `repetivel` dada por NPC `quadro` (6.5): `quests.json: q: giverNpcId: o quadro de avisos 'quadro-de-teste' só dá missões repetivel`;
- tipo de objetivo: `quests.json: q: objectives[0].type: valor 'escoltar' não é falar, derrotar, coletar, ir_ate nem chefe` (ou `campo obrigatório ausente`);
- campo ausente, de outro tipo ou repetido: `quests.json: q: objectives[0].count: campo obrigatório ausente`, `objectives[0].count: campo desconhecido` e `objectives[0].npcId: campo repetido`;
- referência inexistente: `quests.json: q: objectives[0].monsterId: id 'sumido' não existe em monsters.json` (vale para `npcId`, `itemId` e `drops[n].monsterId`);
- quantidade: `quests.json: q: objectives[0].count: 0 é menor que o mínimo 1`;
- item que não é de missão: `quests.json: q: objectives[0].itemId: o item 'espada-de-desbravador' não é do tipo missao`;
- chefe sem `boss`: `quests.json: q: objectives[0].monsterId: o monstro 'rato-de-teste' não é chefe (boss)`;
- lugar fora da convenção: `quests.json: q: objectives[0].localId: id 'Marco' fora da convenção (…)`;
- quedas: `objectives[0].drops[0].chancePercent: 0 é menor que o mínimo 1`, `101 é maior que o máximo 100`, `objectives[0].drops[1].monsterId: monstro 'rato-de-teste' repetido em drops`, `objectives[0].drops[0].quantidade: campo desconhecido` e `objectives[0].drops: lista vazia`;
- item coletado em duas missões fora da exceção do encadeamento: `quests.json: b: objectives[0].itemId: o item 'pedra-com-marca' já é coletado na missão 'a'`;
- pré-requisitos: `quests.json: q: requiredQuests[0]: id 'sumida' não existe em quests.json`, `requiredQuests[0]: a missão não pode exigir a si mesma`, `requiredQuests: lista vazia`, `requiredQuests[1]: id 'a' repetido` e, em cada missão de um ciclo, `quests.json: a: requiredQuests: pré-requisitos em ciclo: a missão acaba exigindo a si mesma`;
- recompensa (6.3): `quests.json: q: rewards: esperado objeto, veio número`, `rewards.experience: -1 é menor que o mínimo 0`, `rewards.items: lista vazia`, `rewards.items[0].itemId: id 'sumido' não existe em items.json`, `rewards.items[0].quantity: 0 é menor que o mínimo 1`, `rewards.items[1].itemId: id 'espada-de-desbravador' repetido`, `rewards.items[0].quantity: campo obrigatório ausente`, `rewards.gold: campo desconhecido`, `rewards.items[0].chance: campo desconhecido` e `rewards.experience: campo repetido`;
- classe do item de recompensa (8.4a): `quests.json: q: rewards.items[0].classId: id 'paladino' não existe em classes.json`, `rewards.items[0].classId: esperado texto, veio número` e `rewards.items[0].classId: a classe 'mago' não está nas classes permitidas do item 'cota-da-palicada'`. A regra de não repetir `itemId` na lista vale também com `classId` diferente.

O `GameData` guarda as missões em `Quests` (ordem do arquivo) e responde `TryGetQuest(id)`. Quem monta o `GameData` à mão (testes) pode deixar as missões vazias (parâmetro opcional).

## `data/appearance.json`

Os valores de aparência escolhíveis na criação de personagem (#155). As opções e as quantidades são **decididas** (#135, `docs/design/2026-11-30-base-do-jogo.md`): gênero (2), tom de pele (4), penteado (6) e cor do cabelo (6), com arte LPC, fixas depois da criação. Os ids e os nomes são **provisórios** (`docs/design/2026-12-03-valores-provisorios-aparencia.md`); o uso no servidor e no protocolo está em `docs/tecnico/personagens.md`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `id` | texto | Convenção de id; é o que o banco grava (`Characters.GenderId`, `SkinToneId`, `HairstyleId`, `HairColorId`) e o que vai no `CharacterLook`. |
| `option` | texto | `genero`, `pele`, `penteado` ou `cor-do-cabelo` (`AppearanceOption.Gender`, `SkinTone`, `Hairstyle`, `HairColor`; lista em `GameDataLoader.AppearanceOptionNames`). |
| `name` | texto | Não vazio: o texto exibido ao jogador. |
| `lpc` | texto | O nome da pasta LPC (`male`, `light`, `long_straight`, `dark_brown`...): minúsculas sem acento, algarismos e `_` simples entre as partes (`^[a-z0-9]+(_[a-z0-9]+)*$`), o que impede barra, ponto e `..`. |

Os ids do Valdren ficam separados dos valores LPC porque estes têm `_` e não seguem a convenção de id. O `lpc` só serve para o cliente achar a pasta, relativa a `client/assets/provisorio/lpc/` (`AppearancePaths` em `src/Valdren.Shared/Appearance/`): corpo em `aparencia/corpo/<lpc do gênero>/<lpc da pele>/`, cabeça em `aparencia/cabeca/<lpc do gênero>/<lpc da pele>/` e cabelo em `aparencia/cabelo/<lpc do penteado>/<lpc da cor>/`, cada uma com as 8 animações (`combat_idle`, `hurt`, `idle`, `shoot`, `slash`, `spellcast`, `thrust`, `walk`; conferidas pelo `AppearanceArtTests`).

Validações extras (`ValidateAppearance`), depois da especificação:

- `lpc` fora do formato: `appearance.json: feminino: lpc: valor '../female' fora do formato (minúsculas sem acento, algarismos e _ simples entre as partes)`;
- `lpc` repetido dentro da mesma opção: `appearance.json: homem: lpc: valor 'male' repetido na opção genero (já usado em 'masculino')` (o mesmo `lpc` em opções diferentes é aceito);
- opção sem nenhum elemento: `appearance.json: option: nenhum elemento com a opção cor-do-cabelo`.

As demais recusas são as de sempre: `option` fora dos quatro valores (`appearance.json: olhos-azuis: option: valor 'olhos' não é genero, pele, penteado nem cor-do-cabelo`), `name` vazio (`appearance.json: feminino: name: texto vazio`), id fora da convenção ou repetido e campo desconhecido.

Hoje o arquivo tem as 18 opções decididas. O `GameData` guarda os valores em `Appearance` (ordem do arquivo) e responde `TryGetAppearance(id)` e `IsAppearance(id, opção)` (o id existe **e** é da opção pedida; comparação exata). Quem monta o `GameData` à mão (testes) pode deixar a aparência vazia (parâmetro opcional); com ela vazia, nenhuma criação de personagem é aceita.

## `data/sons.json`

A tabela de sons do cliente (#273): evento para arquivos e zona para música e ambiente. Não segue o envelope dos outros arquivos e o `GameDataLoader` não a lê; quem lê é o `SoundDataParser` (`src/Valdren.Shared/Audio/`), no cliente. Os arquivos e as licenças estão em `docs/arte/2026-12-04-sons.md`; como o cliente usa a tabela, em `docs/tecnico/som.md`. Marcado com `"provisorio": true`.

| Campo | Tipo | Regra |
| --- | --- | --- |
| `pasta` | texto | Começa com `res://` e termina com `/` (hoje `res://assets/audio/`). Os outros caminhos são relativos a ela. |
| `efeitos` | objeto | Id do evento para a lista de arquivos. Todo evento de `SoundEvents.All` (22) precisa existir, com ao menos um arquivo; evento desconhecido é erro, para pegar erro de digitação. Arquivos `.ogg` ou `.wav`. |
| `musicas` | objeto | Id da música para o arquivo, só `.ogg`. |
| `ambientes` | objeto | Id do ambiente para o arquivo, só `.ogg`. |
| `zonas` | objeto | Id da zona (e `login`, das telas de entrada) para `{ "musica", "ambiente" }`. A `musica` existe em `musicas`; o `ambiente` é `null` ou existe em `ambientes`. |
| `padrao` | objeto | Música e ambiente da região para zona fora de `zonas`, com as mesmas regras. |
| `musicaDeChefe` | texto | Existe em `musicas`; toca perto de um monstro com `"boss": true`. |
| `crossfadeSegundos` | número | Maior que 0 e no máximo 10. |

Todo arquivo é relativo: sem `/` no começo, sem `:`, sem `\` e sem `..`. O parser junta todos os erros numa lista, em vez de parar no primeiro. O `SoundAssetsTests` confere ainda que cada arquivo existe em `client/assets/audio/`, com o `.import` ao lado e a linha no `CREDITS.csv`, e que toda zona de `data/zones/` está em `zonas`.

## Como a validação funciona

O carregador lê cada arquivo com `JsonDocument` e confere elemento por elemento contra a especificação do arquivo. Não para no primeiro problema: junta todos os erros de todos os arquivos numa única carga e só monta o `GameData` quando não há nenhum.

Recusa, cada caso com uma mensagem:

- arquivo esperado ausente, ou que não pôde ser lido;
- JSON malformado (com linha e coluna; comentários e vírgula sobrando também são recusados);
- raiz que não é objeto;
- `provisorio` ausente ou não booleano;
- coleção ausente ou que não é lista;
- elemento que não é objeto;
- campo obrigatório faltando;
- tipo errado (texto onde se espera número, número não inteiro ou fora de 32 bits, número onde se espera texto);
- texto obrigatório vazio (ou só com espaços);
- valor fora dos permitidos (`behavior`, `basicAttack`, `targetType`, `type` e `slot` dos itens);
- booleano (`stackable`, `twoHanded`) que não é `true` nem `false` (tipo de campo `DataFieldKind.Boolean`);
- objeto (`bonuses`, `visual`) que não é objeto (tipo de campo `DataFieldKind.Object`; a forma do objeto fica numa validação extra do arquivo);
- lista de objetos (`effects`, `choices`) vazia, que não é lista ou com elemento que não é objeto;
- lista de referências (`allowedClasses` e `startingEquipment`, tipo de campo `DataFieldKind.ReferenceList`) que não é lista, vazia, com elemento que não é texto, vazio ou repetido; cada elemento vira uma referência, com erro no campo `<nome>[n]`;
- campo desconhecido, no envelope ou no elemento, e campo repetido no mesmo objeto;
- `id` ausente, fora da convenção ou repetido na coleção;
- referência a id que não existe na coleção alvo (campo do tipo referência ou lista de referências: o `classId` de `skills.json`, o `allowedClasses` de `items.json`, o `startingEquipment` e o `startingSkill` de `classes.json` e o `dialog` de `npcs.json`), por exemplo `skills.json: golpe: classId: id 'guerreiro' não existe em classes.json`;
- `minLevel` menor que 1 ou `maxLevel` menor que `minLevel`;
- atributo de classe abaixo do mínimo (`maxHp`, `maxMp` e `attackRangeTiles` menores que 1, `attackIntervalMs` menor que 100, qualquer outro atributo ou ganho por nível negativo), por exemplo `classes.json: dk: attackIntervalMs: 99 é menor que o mínimo 100`;
- número de monstro abaixo do mínimo (`maxHp`, `attackRangeTiles` e `chaseRadiusTiles` menores que 1, `attackIntervalMs` menor que 100, `stepDurationMs` menor que 50, `respawnMs` menor que 1000, qualquer outro número negativo) ou `chaseRadiusTiles` menor que `perceptionRadiusTiles`, por exemplo `monsters.json: saqueador: respawnMs: 999 é menor que o mínimo 1000` e `monsters.json: saqueador: chaseRadiusTiles: 4 é menor que perceptionRadiusTiles (5)`;
- curva de níveis fora das regras de `data/levels.json` (seção acima);
- skill fora das regras de `data/skills.json` (seção acima): nível acima de 30, alcance ou raio incoerentes com o tipo de alvo, efeito com tipo, campo ou valor inválido, ou incompatível com o alvo;
- item fora das regras de `data/items.json` (seção acima): campos de equipamento fora do tipo ou faltando, campos de consumível fora do tipo, faltando ou somando 0 (#233), pilha incoerente, duas mãos fora da mão principal, nível acima de 30, bônus inválido ou visual inválido;
- equipamento inicial fora das regras de `startingEquipment` em `data/classes.json` (seção acima): item que não é equipamento, de outra classe ou acima do nível 1, dois itens no mesmo espaço ou mão secundária com arma de duas mãos;
- skill inicial fora das regras de `startingSkill` em `data/classes.json` (seção acima): de outra classe, acima do nível 1, com alvo diferente de `inimigo` ou sem efeito de dano;
- nó de diálogo fora das regras de `data/dialogs.json` (seção acima): escolha sem texto, sem `next` nem `action` ou com os dois, `next` inexistente, ação desconhecida, `minLevel` fora de 1 a 30, `classId` inexistente, `skillId` ausente com `ensinar-skill`, presente em outra escolha ou inexistente, `questId` ausente com `aceitar_missao` ou `entregar_missao`, presente em outra escolha ou inexistente, campo desconhecido, ou nó sem escolha sem condição;
- missão fora das regras de `data/quests.json` (seção acima): categoria, nível, NPC, objetivo (tipo, campos, valores, referências, item que não é de missão, chefe sem `boss`, quedas), item coletado em duas missões, pré-requisito inexistente, da própria missão ou em ciclo, recompensa inválida (experiência negativa, item inexistente, do tipo `missao` ou repetido, quantidade menor que 1, lista vazia, campo desconhecido, `classId` inexistente, que não é texto ou de classe que não pode usar o equipamento).

Cada mensagem traz o arquivo, o id do elemento (ou a posição `[n]` quando o id falta, é inválido ou repetido) e o campo, separados por `": "`:

```text
monsters.json: saqueador: behavior: valor 'bravo' não é passivo, defensivo nem agressivo
classes.json: [3]: id: id 'dk' repetido (já usado em [0])
classes.json: provisorio: campo obrigatório ausente
monsters.json: arquivo ausente
```

### No servidor

O `Program.cs` carrega `data/` (copiada ao lado do executável) **antes** das migrações do banco, por `GameDataSetup.TryLoad`. Com erro, escreve em `Console.Error` uma linha de cabeçalho ("Os dados do jogo em '<pasta>' têm N erro(s):") e um erro por linha, e o servidor sai com código **5**. Os outros códigos de saída: 1 (porta ocupada), 2 (configuração inválida), 3 (zonas inválidas), 4 (banco).

### No cliente

Os mesmos arquivos entram no assembly do cliente como recursos embutidos (nome lógico `data/<arquivo>.json`) e são validados uma vez pelo mesmo carregador (`client/ClientGameData.cs`). Com erro, cada um vai para o log do Godot (`GD.PushError`), a tela de criação mostra "Não foi possível ler os dados do jogo." (texto provisório) e o botão Criar fica desabilitado; a lista de personagens mostra o id da classe no lugar do nome.

### Nos testes

`tests/Valdren.Tests/GameDataContentTests.cs` carrega os arquivos reais de `data/` (copiados para a saída dos testes) e confere o conteúdo, inclusive as 12 skills reais de `data/skills.json` (ids, níveis por classe, papel de cada classe e textos preenchidos): mudar um campo em `data/` para um valor inválido quebra esse teste. `tests/Valdren.Tests/GameDataLoaderTests.cs` cobre cada recusa, com arquivos de casos inválidos em `tests/Valdren.Tests/GameData/` (`varios-erros/`, `malformado/`, `sem-monstros/`; cada pasta tem `levels.json`, `skills.json`, `items.json`, `dialogs.json`, `npcs.json` e `quests.json` válidos, para a lista de erros esperada não mudar). `tests/Valdren.Tests/QuestDataLoaderTests.cs` cobre a carga de `quests.json` e cada recusa, com a mensagem exata, sobre os arquivos reais somados aos de `tests/Valdren.Tests/GameData/missoes-de-teste/` (`TestQuests`: missões, monstros, inclusive um chefe de teste, NPCs e nós de teste); o `questId` das escolhas fica em `DialogDataLoaderTests` e o `boss` em `GameDataLoaderTests`. `tests/Valdren.Tests/DialogDataLoaderTests.cs` cobre a carga de `dialogs.json` e `npcs.json` e cada recusa, com a mensagem exata; `tests/Valdren.Tests/DialogRulesTests.cs` cobre as escolhas visíveis; o conteúdo real (a Capitã e os três nós) é conferido em `GameDataContentTests`. `tests/Valdren.Tests/SkillDataLoaderTests.cs` cobre a carga das skills de teste (`tests/Valdren.Tests/GameData/skills-de-teste/skills.json`, carregadas com os arquivos reais pelo `TestSkills`) e cada recusa de `skills.json`. `tests/Valdren.Tests/ItemDataLoaderTests.cs` cobre a carga de itens e cada recusa de `items.json`, com a mensagem exata; o conteúdo real de `data/items.json` é conferido em `GameDataContentTests`. `tests/Valdren.Tests/ServerGameDataLoadingTests.cs` cobre a carga do servidor.

## Como acrescentar um arquivo novo

1. Escreva `data/<coleção>.json` com o envelope (`"provisorio": true` enquanto os valores forem de teste) e ids na convenção.
2. Crie o `record` em `src/Valdren.Shared/Data/` (e enum, se houver valores fixos, com os nomes do JSON em português).
3. Crie a `DataFileSpec` em `GameDataLoader` (campos, tipo, obrigatório, `MinValue`, `AtLeastField`, `AllowedValues`, `ReferencedCollection`; `Boolean` para `true`/`false`; `ReferenceList` para lista de ids de outra coleção, com `ReferencedCollection`; `ObjectList` para lista de objetos e `Object` para um objeto, com a forma numa validação extra), acrescente-a em `DefaultSpecs` (depois das coleções que ela referencia) e monte a coleção no `GameData` (lista na ordem do arquivo e índice por id).
4. Cópia do arquivo: `data\*.json` já entra em `src/Valdren.Server/Valdren.Server.csproj` (copiado para `data\`), em `tests/Valdren.Tests/Valdren.Tests.csproj` (idem) e em `client/Valdren.Client.csproj` (recurso embutido). Arquivo em subpasta de `data/` precisa de linha nova nos três.
5. Testes: o conteúdo esperado em `GameDataContentTests` e os casos de validação novos (valor fora do permitido, referência inexistente etc.) em `GameDataLoaderTests`.
6. Atualize este documento com os campos do arquivo.
