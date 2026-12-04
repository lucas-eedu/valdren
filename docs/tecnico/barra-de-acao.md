# Barra de ação

Data: 2026-12-04

Status: regras técnicas da issue #233. Aplica o que está **decidido** pelo Lucas em 2026-12-03 (corpo da issue): muitas skills por classe, numa barra grande salva por personagem no servidor, com skills, buffs e consumíveis colocados por arrastar e soltar, recarga radial com os segundos, contador dos consumíveis, uso automático marcado com o clique direito (o uso de fato é do macro de caça, #232), teclas configuráveis e a vida e a mana com o valor numérico acima da barra. O tamanho (24 espaços), o espaço central, as teclas padrão e a marca do automático foram **decididos por delegação** nos comentários "Missão: decisão" da issue; o resto dos números, textos e posições é **decidido por delegação, 2026-12-04, a revisar**: ver `docs/design/2026-12-04-valores-provisorios-barra-de-acao.md`.

Substitui a barra de 5 skills montada sozinha (`SkillBar`, `docs/tecnico/mestres-e-barra-de-skills.md`).

## Onde está o código

Biblioteca compartilhada (`src/Valdren.Shared`, `net8.0`):

- `ActionBar/ActionBarSlotKind.cs`: `Empty = 0`, `Skill = 1`, `Item = 2` (`byte`).
- `ActionBar/ActionBarEntry.cs`: `ActionBarEntry(Slot, Kind, RefId, AutoUse)`, `[MemoryPackable]`, fora da união (como o `CharacterSummary`).
- `ActionBar/ActionBar.cs`: o estado puro de 24 espaços, com `TrySet`, `TryMove`, `PlaceInFirstEmpty`, `ToEntries`, `FromEntries` (saneamento) e `DefaultFor` (barra padrão). Cada operação devolve os espaços mudados.
- `ActionBar/ActionBarKeymap.cs`: teclas padrão, reservadas, troca com permuta, texto salvo e leitura tolerante, com nomes de tecla em texto (`"1"`, `"Minus"`, `"F7"`), sem tipos do Godot.
- `ActionBar/ActionBarLayout.cs`: retângulos do HUD da barra para uma viewport, presos ao centro inferior.
- `ActionBar/CooldownSweep.cs`: fração escurecida da recarga e segundos arredondados para cima.
- `ActionBar/ClientActionBar.cs`: espelho da barra no cliente (espaços, aprendidas, recargas de skill e de item, falta de mana e a ação de cada espaço), no lugar do antigo `Skills/SkillBar.cs`.
- `ActionBar/ActiveEffectsView.cs`: buffs e debuffs da própria entidade.
- `ActionBar/ActionBarTexts.cs`: textos da barra, do livro de skills, da troca de teclas, das recusas de item e das dicas.
- `Items/ConsumableRules.cs`: regra pura do uso de consumível e o enum `ItemUseRejectReason`.
- `Data/ItemData.cs` (`ItemType.Consumable`, `ConsumableData`), `Data/GameDataLoader.cs` (tipo `consumivel` e validação), `Data/GameData.cs` (`ClassSkills`), `Items/ItemIcons.cs`, `Items/ItemTooltip.cs`, `Items/ItemActions.cs`, `Items/ClientItemState.cs` (`CountOf`) e `Stats/Vitals.cs` (`RestoreMp`).

Servidor: `GameStep.cs` (pedidos, entrada e skill aprendida), `Characters/OnlineCharacters.cs` (barra e recargas de item no personagem em jogo, barra na cópia), `World/Zone.Heal.cs` (`RestorePlayer`), `World/World.cs` (repasse à zona), `Characters/CharacterSnapshot.cs`, `Characters/CharacterOutcome.cs`, `Characters/ICharacterRepository.cs`, `Characters/EfCharacterRepository.cs`, `Characters/CharacterService.cs`, `Persistence/CharacterActionBarSlot.cs`, `Persistence/ValdrenDbContext.cs` e a migração `20261204120000_AddCharacterActionBar`.

Cliente (controles criados em código, sem `.tscn` novo): `client/ActionBarHud.cs`, `client/ActionBarSlotControl.cs`, `client/BuffRow.cs`, `client/Screens/SkillBookWindow.cs`, `client/Interface/KeymapPreferences.cs`, `client/CombatHud.cs`, `client/Main.cs`, `client/Screens/DialogWindow.cs` e `client/Screens/ItemSlotControl.cs`. Os `.uid` dos scripts novos e o `.import` do `consumivel.png` saem do Godot depois, fora da esteira.

## Estado da barra

- 24 espaços, de 0 a 23 (`ActionBar.SlotCount`). Espaços 0 a 5: fileira de cima à esquerda; 6 a 11: fileira de baixo à esquerda; 12 a 17: fileira de cima à direita; 18 a 23: fileira de baixo à direita.
- O espaço central (nível) não é espaço da barra: não vai ao protocolo nem ao banco.
- Cada espaço é vazio, uma skill ou um item, com a marca de uso automático.
- A mesma skill ou o mesmo item fica em **um só espaço**: pôr de novo em outro espaço esvazia o antigo.

### Validação (`ActionBar.IsAllowed`)

- `Empty`: sempre aceito; esvazia o espaço (e o automático).
- `Skill`: skill existente, da classe do personagem (skill de monstro nunca) e aprendida. No servidor, contam também as aprendidas que a zona ainda não copiou para o personagem em jogo (`GameWorld.IsSkillLearnedInZone`).
- `Item`: item existente do tipo `consumivel`. Ter o item no inventário **não** é exigido.
- Valor de `kind` fora do enum: recusado.

## Protocolo, versão 23

| Mensagem | Tag | Direção | Conteúdo |
| --- | --- | --- | --- |
| `SetActionBarSlot` | 27 | cliente → servidor | `Slot`, `Kind`, `RefId`, `AutoUse` |
| `MoveActionBarSlot` | 28 | cliente → servidor | `FromSlot`, `ToSlot` |
| `UseItem` | 29 | cliente → servidor | `ItemId` |
| `ActionBarState` | 149 | servidor → só o jogador | `Slots`: só os ocupados, em ordem de espaço; igualdade pelo conteúdo |
| `ActionBarSlotChanged` | 150 | servidor → só o jogador | `Slot`, `Kind`, `RefId`, `AutoUse` (vazio: `Empty`, `""`, `false`) |
| `ItemUsed` | 151 | servidor → só o jogador | `ItemId`, `CooldownMs` |
| `ItemUseRejected` | 152 | servidor → só o jogador | `ItemId` (como veio no pedido) e `Reason` |

`ItemUseRejectReason : byte`: `Unknown = 0`, `NotUsable = 1`, `NotInInventory = 2`, `OnCooldown = 3`, `AlreadyFull = 4`. Nenhuma tag antiga mudou.

## Servidor

- **Entrada**: o jogador recebe o `ActionBarState` logo depois do `InventoryState` (a ordem é `PlayerStatus`, `LearnedSkills`, `InventoryState`, `ActionBarState`, `ActiveQuests`).
- **`SetActionBarSlot`**: sessão fora do jogo ou espaço fora de 0 a 23, ignorado sem resposta. Aceito, um `ActionBarSlotChanged` por espaço mudado (o pedido e, se for o caso, o espaço que perdeu a mesma skill ou o mesmo item). Recusado, o `ActionBarSlotChanged` com o valor **atual** do espaço pedido, para o cliente se acertar.
- **`MoveActionBarSlot`**: com os dois espaços válidos e diferentes, troca os conteúdos (com a marca de automático) e manda os dois `ActionBarSlotChanged`; em qualquer outro caso, ignora.
- **Skill aprendida** com o mestre que ainda não está na barra: quando passa da zona ao personagem em jogo, vai ao primeiro espaço vazio (0 a 23), com o `ActionBarSlotChanged`. Com a barra cheia, não entra. A que foi aprendida e desconectou no mesmo passo vai às aprendidas da cópia, mas não à barra.
- Mudar a barra **não salva na hora**: vale o gatilho de sempre (`docs/tecnico/personagens.md`).

## Consumíveis (`UseItem`)

Pedido do clique duplo no inventário ou da barra. A primeira regra que falha decide (`ConsumableRules.Check`):

1. Jogador morto ou fora do jogo: ignorado, sem resposta.
2. Item inexistente ou que não é `consumivel` → `ItemUseRejected(NotUsable)`.
3. Sem o item no inventário → `NotInInventory`.
4. Recarga do item ainda correndo → `OnCooldown`.
5. Nada a restaurar (vida cheia num item só de vida, mana cheia num item só de mana, ou as duas cheias num item misto) → `AlreadyFull`.

O uso aceito tira 1 unidade (`Inventory.TryRemove`), restaura até o máximo pela zona (`Zone.RestorePlayer`, o mesmo caminho do `HealAtNpc`; sem `EntityHealed`), manda os `InventorySlotChanged` dos espaços mudados, o `PlayerStatus` no fim do mesmo passo e o `ItemUsed(itemId, cooldownMs)` só ao jogador. Vale em combate e em zona segura. A recarga é **por item**, fica no personagem em jogo (`OnlineCharacter.ItemCooldownEnd`, pelo relógio do ciclo), sobrevive à troca de zona e à morte e não é gravada (sair e entrar zera). A recusa não gasta nada.

## Gravação

- Tabela `CharacterActionBar` (migração `20261204120000_AddCharacterActionBar`): `CharacterId` (`bigint`, chave estrangeira para `Characters`, apaga em cascata), `Slot` (`integer`), `Kind` (`smallint`), `RefId` (até 64) e `AutoUse` (`boolean`); chave primária `(CharacterId, Slot)`. Ver `docs/tecnico/banco.md`.
- `CharacterSnapshot.ActionBar` (último parâmetro opcional; nulo vira vazio), na igualdade, no hash e no `ToString`.
- `EfCharacterRepository.SaveSnapshotAsync` troca as linhas de `CharacterActionBar` na **mesma transação** do personagem; erro no meio desfaz tudo. Apagar o personagem apaga a barra pela cascata.
- Carga: `ICharacterRepository.LoadActionBarAsync` (ordem de espaço). `CharacterService.EnterAsync`, depois da garantia da skill inicial, saneia (`ActionBar.FromEntries`): espaço fora de 0 a 23, tipo inválido, skill inexistente, de outra classe ou não aprendida, item inexistente ou que não é consumível, ou referência repetida (fica a do menor espaço) é descartada com **uma linha de log por entrada**, sem recusar a entrada e sem apagar nada do banco.
- **Sem nenhuma linha salva** (personagem novo ou anterior à migração), a entrada monta a barra padrão (`ActionBar.DefaultFor`): as aprendidas em `GameData.InBarOrder` a partir do espaço 0, o que põe a skill inicial da classe (`startingSkill`, #230) no espaço 0 (tecla `1`). Uma barra esvaziada pelo jogador e salva assim também não tem linha: na próxima entrada, volta a padrão.

## Cliente

### HUD (`ActionBarHud`)

Posições do `ActionBarLayout`, presas ao centro inferior; na base 960×540:

| Elemento | Posição |
| --- | --- |
| Barra (dois blocos de 6 × 2 espaços de 32 px, folga 2, e o espaço central de 44 px, folga 8) | x 248..712, y 466..532 |
| Vida (acima do bloco esquerdo) e mana (acima do direito), "atual / máximo" | vida x 248..450, mana x 510..712, y 448..462 |
| Fileira de buffs (acima da mana) | x 510..712, y 414..444 |
| Avisos curtos e a dica "F — Falar" | x 400..712, y 384..406 e 360..382 |
| Janela de diálogo | x 396..784, base em y 410, cresce para cima |

O fundo é o `panel_brown.png` do kit CC0 em 9-slice. O espaço central mostra o nível do último `PlayerStatus` numa moldura, sem ação nem tecla. No canto inferior esquerdo ficam só o nível e a experiência (`CombatHud`).

### Cada espaço (`ActionBarSlotControl`)

- O ícone: skill pelo `SkillIconTextures`; consumível pelo `ItemIcons` (`consumivel`).
- A tecla configurada no canto superior esquerdo (`ActionBarKeymap.Label`: `Minus` vira `-`, `Equal` vira `=`).
- A recarga como setor escuro que começa no topo e vai no sentido horário; a parte vencida clareia, então o setor encolhe no sentido horário (`CooldownSweep.Fraction`), com os segundos arredondados para cima. Skill: pelo `SkillUsed` da própria entidade e o `cooldownMs` dela. Item: pelo `ItemUsed`.
- O tom vermelho da falta de mana nas skills (`CurrentMp` do último `PlayerStatus` menor que o custo).
- Nos consumíveis, o contador `ClientItemState.CountOf` no canto inferior direito; com 0, o ícone esmaece e o espaço continua.
- A moldura dourada do uso automático, quando marcada.
- A dica: nome da skill ou do item e "Uso automático: ligado/desligado".

### Gestos

- **Arrastar**: uma skill aprendida do livro de skills, ou um consumível do inventário, até um espaço manda `SetActionBarSlot(espaço, tipo, id, false)`; de um espaço para outro manda `MoveActionBarSlot`; de um espaço para fora da barra (nenhum controle aceita) manda `SetActionBarSlot(espaço, Empty, "", false)`. Equipamento e item de missão não entram. A tela só muda com a resposta do servidor.
- **Clique direito** num espaço ocupado: `SetActionBarSlot` com o mesmo conteúdo e o automático invertido; no vazio, nada.
- **Clique esquerdo** num espaço: o mesmo que a tecla.
- **Clique duplo** num consumível do inventário: `UseItem` (`ItemActions.InventoryDoubleClick`).

### Ação de cada espaço (`ClientActionBar.Press`)

- Skill: a regra de antes (`inimigo` com monstro no alvo usa nele, senão "Selecione um alvo."; `aliado` no jogador do alvo ou no próprio; `proprio` no próprio; `area_no_chao` entra na mira).
- Consumível: `UseItem(id)`; com o contador 0, a recusa local "Você não tem este item.", sem mandar nada.
- Vazio ou id desconhecido: nada.

### Teclas

- Padrão: espaços 0 a 5 `1` a `6`; 6 a 11 `F1` a `F6`; 12 a 17 `7`, `8`, `9`, `0`, `-` e `=`; 18 a 23 `F7` a `F12`. São teclas físicas, sem modificador.
- Aceitas: A–Z (menos as reservadas), 0–9, `-`, `=` e F1–F12. Reservadas: W, A, S, D, F, I, C, L, M, K, Tab, Esc, Enter e o Enter do teclado numérico.
- Com o diálogo visível, `1` a `9` continuam escolhendo a opção e não usam a barra.
- O mapa fica em `user://preferencias.cfg`, seção `teclas`, chave `barra` (`KeymapPreferences`), com as 24 teclas separadas por vírgula; vale para todos os personagens da máquina. Texto inválido (quantidade errada, tecla reservada, não aceita ou repetida) volta ao padrão inteiro.

### Livro de skills (`SkillBookWindow`, tecla K)

Janela de 360×320 no centro, com todas as skills da classe em ordem de nível (`GameData.ClassSkills`). As aprendidas podem ser arrastadas (ícone ou nome) até um espaço; as não aprendidas ficam esmaecidas, com a dica "Aprenda com o mestre da classe." e o nível. O botão "Teclas" troca a lista pelos 24 espaços com a tecla de cada um: clicar num espaço e apertar uma tecla permitida troca a tecla (se ela já for de outro espaço, os dois trocam); tecla reservada mostra "Esta tecla já tem outra função." e não muda nada; Esc cancela a troca; "Restaurar padrão" volta às teclas da tabela. O Esc fecha o livro na ordem: diálogo, mira, diário, **livro de skills**, painel da caça (#232), janelas de itens, alvo.

### Buffs (`BuffRow`)

Buffs e debuffs da **própria entidade** (`ActiveEffectsView`, a partir do `EffectApplied` e do `EffectRemoved`), em ordem de chegada (renovar mantém o lugar), com o ícone da skill que aplicou o efeito e o tempo restante embaixo (segundos arredondados para cima; a partir de 60 s, "Nm"). Até 9 ícones; com mais, os 8 primeiros e "+N". Debuff com borda vermelha. A fileira é limpa no `ZoneChange` (os efeitos voltam com os `EffectApplied` da chegada) e na volta ao login.

### Avisos

`ItemUseRejected` aparece como aviso curto (`ActionBarTexts.ItemUseRejected`): "Este item não pode ser usado.", "Você não tem este item.", "Item em recarga.", "Sua vida já está cheia.", "Sua mana já está cheia." ou "Vida e mana já estão cheias.". As linhas de aviso do loot no chat (#231) não mudam.

## Testes

- `ActionBarTests`: `TrySet`, `TryMove`, conteúdo único, `PlaceInFirstEmpty`, cada descarte do `FromEntries` e o `DefaultFor` (a skill inicial no espaço 0, o resto em `InBarOrder`, sem o corte em 5; os testes de ordem da antiga `SkillBarTests`), e `GameData.ClassSkills`.
- `ActionBarKeymapTests`, `ActionBarLayoutTests` (960×540 sem cobrir chat, nível e experiência, minimapa e missão atual, pelo `MinimapLayout` (#234); 1280×720 com os mesmos tamanhos), `CooldownSweepTests`, `ActiveEffectsViewTests`, `ConsumableRulesTests` e `ActionBarTextsTests`.
- `ClientActionBarTests` (substitui `SkillBarTests`): recargas de skill e de item, mana, `Press` por tipo de alvo e de item, espaço vazio e a mira de área.
- `ActionBarStepTests` (pelo `GameStep`, sem rede): `ActionBarState` na entrada, respostas a `SetActionBarSlot` e `MoveActionBarSlot`, skill aprendida no primeiro espaço vazio (e contando antes de passar ao personagem), barra na cópia, `UseItem` aceito, cada recusa, recarga e recarga mantida na troca de zona.
- `Persistence/ActionBarPersistenceTests` (Testcontainers): salvar e carregar, troca da barra, isolamento, erro no meio sem gravação parcial, cascata e a entrada com a barra padrão e a salva. `Persistence/MigrationTests` confere a migração como a última, as colunas, a chave e a cascata.
- Ajustados: `StartingSkillTests`, `ProtocolTests`, `MessageCodecTests`, `GameStepTests`, `QuestTests`, `CharacterServiceTests`, `ItemDataLoaderTests`, `ItemIconsTests`, `ItemTooltipTests`, `ItemActionsTests`, `ItemUsabilityTests`, `ClientItemStateTests`, `GameDataContentTests`, `MainQuestsAct1Tests`, `FakeCharacterRepository` e `FakeCharacterRequests`.

## O que fica fora

- O uso automático de fato e o limiar das poções ficam no macro de caça (#232): ver `docs/tecnico/macro-de-caca.md`.
- A ultimate no espaço central.
- Os espaços extras de montaria e de retorno (os sistemas não existem).
- A arte final dos ícones e da barra.
- A loja, o loot de monstro com tônico e outras fontes de tônico.
