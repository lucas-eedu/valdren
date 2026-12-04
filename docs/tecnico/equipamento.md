# Equipamento (equipar e desequipar no servidor)

Data: 2026-12-02

Status: tarefa 5.2 de `docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`. Os 8 espaços e a regra de duas mãos bloqueando a mão secundária são **decididos** (`docs/design/2026-11-30-base-do-jogo.md`), assim como nascer com o set e a arma iniciais já equipados (`docs/design/2026-12-01-regiao-campos-de-tharn.md`). Os itens iniciais, os bônus e as regras de detalhe abaixo marcadas como provisórias são **proposta provisória** (ver `docs/design/2026-12-02-valores-provisorios-equipamento.md`).

Fica fora desta tarefa: o boneco em camadas (5.3), as telas de inventário e equipamento (5.4) e os sets reais (8.6, que já entraram: ver "Personagem novo").

## Espaços

Os 8 espaços seguem a ordem do enum `EquipmentSlot` (a mesma de `slot` em `data/items.json`):

| Valor | Espaço | No JSON |
| --- | --- | --- |
| 0 | Mão principal | `mao_principal` |
| 1 | Mão secundária | `mao_secundaria` |
| 2 | Elmo | `elmo` |
| 3 | Torso | `torso` |
| 4 | Perna | `perna` |
| 5 | Luva | `luva` |
| 6 | Bota | `bota` |
| 7 | Capa | `capa` |

## Regras

Classe pura `Equipment` em `src/Valdren.Shared/Items/`, sem rede nem banco. No servidor, só a thread do ciclo mexe nela. Toda operação recusada deixa o inventário e o equipamento exatamente como estavam. A operação aceita devolve um `EquipmentChange` com os espaços do inventário mudados (ordem crescente) e os espaços de equipamento mudados (ordem do enum).

- **Equipar** (`TryEquip(inventário, espaçoDoInventário, espaço, classe, nível)`), nesta ordem de conferência:
  1. espaço do inventário de 0 a 29 e espaço de equipamento do enum (`InvalidSlot`);
  2. espaço do inventário ocupado (`EmptySource`);
  3. item do tipo `equipamento` (`NotEquipment`);
  4. espaço pedido igual ao `slot` do item (`WrongSlot`);
  5. classe do personagem em `allowedClasses` (`WrongClass`);
  6. nível do personagem pelo menos o `requiredLevel` (`LevelTooLow`);
  7. mão secundária com arma de duas mãos na principal (`OffHandBlocked`).
- O item que estava no espaço volta para o **mesmo espaço do inventário** de onde saiu o novo (PROVISÓRIO). Por isso a troca simples nunca falta lugar, mesmo com o inventário cheio.
- **Duas mãos:** equipar arma de duas mãos com a mão secundária ocupada manda a secundária para o inventário: para o espaço que vagou, se a principal estava vazia; senão para o primeiro espaço vazio do inventário (PROVISÓRIO). Sem lugar, recusa com `InventoryFull` sem mudar nada.
- **Desequipar** (`TryUnequip(inventário, espaço)`): espaço do enum (`InvalidSlot`) e ocupado (`EmptySource`). O item vai para o inventário com `Inventory.TryAdd`; como equipamento não empilha, ocupa o primeiro espaço vazio. Inventário cheio: `InventoryFull`, sem mudar nada.
- **Jogador morto** não equipa nem desequipa (`Dead`, PROVISÓRIO). Essa conferência é do `GameStep`, antes da classe `Equipment`.

Os motivos são o enum `EquipmentRejectReason` (valores fixos, vão para o cliente): `None` 0, `InvalidSlot` 1, `EmptySource` 2, `NotEquipment` 3, `WrongSlot` 4, `WrongClass` 5, `LevelTooLow` 6, `OffHandBlocked` 7, `InventoryFull` 8, `Dead` 9.

## Atributos

`Equipment.TotalBonuses()` soma os bônus de todos os itens equipados num `CharacterStats` só com os 6 atributos de `bonuses` (vida e mana máximas, ataques e defesas); intervalo, alcance e regenerações ficam em 0. O servidor passa essa soma como modificador ao `StatCalculator.Compute(classe, nível, [bônus])`:

- ao entrar no mundo;
- ao equipar ou desequipar;
- na subida de nível.

O resultado (classe, nível e equipamento) é a **base** que a zona recebe; os efeitos de skill (`buff`/`debuff`) incidem sobre ela, e os em porcentagem são calculados sobre essa base (PROVISÓRIO). Equipar ou desequipar troca as máximas de vida e mana **sem curar**: a vida atual não sobe ao equipar um item com `maxHp` e é cortada no máximo novo ao desequipar.

## Aparência

`Equipment.AppearanceIds()` devolve os 8 ids de item na ordem de `EquipmentSlot`, com `""` no espaço vazio. A zona guarda a aparência de cada jogador e a envia no `EntityAppearance`:

- logo depois do `EntitySpawned` de cada **jogador** (entrada, movimento para a área de interesse, troca de zona), antes do `EntityDied` e dos `EffectApplied`. Criaturas (monstros e NPCs) não têm `EntityAppearance`;
- a cada troca de equipamento, a quem vê o tile do jogador, inclusive ele mesmo.

O próprio jogador usa o `EntityAppearance` da própria entidade como estado do seu equipamento; não há mensagem separada de estado (PROVISÓRIO). A troca de zona leva a aparência no `PlayerCombatant`.

Desde a versão 20 do protocolo (issue #155), o `EntityAppearance` leva também o `Look` (`CharacterLook`: gênero, tom de pele, penteado e cor do cabelo, escolhidos na criação; ver `docs/tecnico/personagens.md`). Ele vai junto sempre, nos mesmos momentos de antes, sem mensagem nova: a entidade da zona guarda o `Look` (nulo vira a aparência padrão), a troca de equipamento o mantém, e a troca de zona e o renascimento o preservam pelo `PlayerCombatant`. O cliente ainda desenha o boneco com o corpo único; o desenho com o `Look` é da #158.

## Protocolo (versão 11)

| Mensagem | Tag | Sentido | Conteúdo |
| --- | --- | --- | --- |
| `EquipItem` | 13 | cliente → servidor | `InventorySlot` (0 a 29), `Slot` (`EquipmentSlot`). |
| `UnequipItem` | 14 | cliente → servidor | `Slot` (`EquipmentSlot`). |
| `EntityAppearance` | 122 | servidor → cliente | `EntityId`, `Slots`: 8 ids na ordem de `EquipmentSlot`, `""` no vazio; desde a versão 20, `Look` (`CharacterLook`). |
| `EquipmentRejected` | 123 | servidor → cliente | `Reason` (`EquipmentRejectReason`). |

`EntitySpawned` não mudou. Ordem das mensagens de um pedido aceito, no mesmo passo:

1. um `InventorySlotChanged` por espaço do inventário mudado, em ordem crescente;
2. o `EntityAppearance` novo, a quem vê o jogador e a ele;
3. no fim do passo, o `PlayerStatus` com os atributos novos.

Toda recusa de sessão em jogo é respondida com um `EquipmentRejected` só a quem pediu (PROVISÓRIO), diferente do `MoveInventoryItem`, que ignora pedido inválido. Sessão fora do jogo nunca recebe resposta de equipamento: na seleção de personagem, o handshake trata a mensagem. Equipar ou desequipar não salva na hora: a cópia sai nos gatilhos de sempre (ver `docs/tecnico/personagens.md`). Desde a tarefa 5.3, o cliente usa o `EntityAppearance` para montar o boneco em camadas de cada jogador, inclusive o próprio (ver `docs/tecnico/boneco-em-camadas.md`); desde a tarefa 5.4, o `EquipmentRejected` aparece como aviso curto nas telas de inventário e equipamento (ver `docs/tecnico/telas-de-itens.md`).

## Personagem novo

`data/classes.json` tem, em cada classe, o campo `startingEquipment` (formato e validações em `docs/tecnico/formato-de-dados.md`). `CharacterService.CreateAsync` monta o equipamento com esses itens, cada um no espaço do próprio `slot`, calcula os atributos do nível 1 **com** os bônus e grava a vida e a mana cheias já com eles. O inventário começa vazio. Desde a tarefa 8.6, o equipamento inicial de cada classe é a arma do nível 1 (mais o escudo no DK e no Healer) e as 6 peças do set do nível 1 da classe, então os 8 espaços começam ocupados (a secundária fica vazia no Arqueiro e no Mago, pela arma de duas mãos); itens e vida e mana do personagem novo em `docs/design/2026-12-02-valores-provisorios-equipamento.md`. Classe montada à mão (nos testes) com equipamento inicial incoerente recusa a criação com `RejectReason.Unknown` e uma linha de log, sem gravar nada.

Personagens criados antes da migração `AddCharacterEquipment` ficam sem equipamento: não há preenchimento retroativo. Só os criados depois nascem equipados.

## Carga ao entrar

`CharacterService.EnterAsync` lê o equipamento (`ICharacterRepository.LoadEquipmentAsync`, em ordem de espaço) depois das gravações pendentes do personagem, como o inventário, e confere as entradas com `Equipment.TryFromEntries` contra o `GameData`. A carga confere: espaço do enum, espaço repetido, item existente, item do tipo equipamento, `slot` do item igual ao espaço e mão secundária ocupada com arma de duas mãos na principal. **Não** reconfere classe nem nível (PROVISÓRIO): se `data/` mudar o nível exigido de um item, o personagem entra e o item continua equipado.

As mensagens de problema são:

- `espaço N fora do intervalo 0 a 7`;
- `espaço <nome> repetido`;
- `item 'x' no espaço <nome> não existe em items.json`;
- `item 'x' no espaço <nome> não é equipamento`;
- `item 'x' no espaço <nome> é do espaço <outro>`;
- `item 'x' no espaço mao_secundaria com a arma de duas mãos 'y' no espaço mao_principal`.

Desde a #222 (decidido por delegação, 2026-12-03, a revisar), antes do `Equipment.TryFromEntries` o `CharacterService.EnterAsync` **descarta** a entrada cujo item não existe mais em `data/items.json`, com uma linha de log por entrada (`Item '<id>' do espaço <nome> do equipamento do personagem <id> descartado: não existe em data/items.json.`, com o nome do espaço como nas mensagens acima, por exemplo `torso`), sem recusar a entrada. Nada é apagado do banco na entrada: a próxima gravação do personagem troca as linhas.

As outras falhas continuam recusando a entrada com `RejectReason.Unknown` e uma linha de log (`Entrada recusada do personagem <id>: equipamento inválido: <problema>.`), sem descartar nada. O equipamento filtrado vai ao ciclo no `LoadedCharacter.Equipment`; o `GameStep` monta o `Equipment` do personagem em jogo (`OnlineCharacter.Equipment`) e, se mesmo assim a carga falhar ali, fecha a sessão sem entrar.

## Gravação

A cópia de salvamento (`CharacterSnapshot`) leva o equipamento inteiro (`Equipment`, array montado no ciclo com `Equipment.ToEntries()`). `EfCharacterRepository.SaveSnapshotAsync` grava o personagem, o inventário e o equipamento numa **única transação**: depois de trocar as linhas de `CharacterItems`, apaga as linhas de `CharacterEquipment` do personagem, insere as da cópia e só então faz o `CommitAsync`. Qualquer exceção desfaz tudo.

A criação (`TryAddAsync(personagem, equipamento, …)`) também usa uma transação: insere o personagem, `SaveChangesAsync` para ter o id, insere as linhas do equipamento inicial, `SaveChangesAsync` e `CommitAsync`. Nome repetido continua devolvendo `false` sem gravar nada.

Tabela `CharacterEquipment` (migração `20261202170000_AddCharacterEquipment`): `CharacterId`, `Slot` (o valor inteiro de `EquipmentSlot`) e `ItemId` (até 64, `ItemIdMaxLength`), com chave primária `(CharacterId, Slot)` e chave estrangeira para `Characters` com exclusão em cascata. Espaço vazio não tem linha. Ver `docs/tecnico/banco.md`.

## Testes

- `tests/Valdren.Tests/EquipmentTests.cs`: equipar e trocar, cada recusa sem mudar nada, duas mãos com a secundária ocupada (com e sem lugar no inventário), secundária bloqueada, desequipar com e sem lugar, soma dos bônus, aparência e a carga, sem rede nem banco.
- `tests/Valdren.Tests/EquipmentStepTests.cs`: atributos com os bônus e `EntityAppearance` ao entrar, `EquipItem` e `UnequipItem` com as mudanças, `EntityAppearance` a quem vê, `PlayerStatus` sem cura, `EquipmentRejected` em cada recusa (inclusive jogador morto) e a cópia com o equipamento.
- `tests/Valdren.Tests/CharacterServiceTests.cs`: personagem novo com o equipamento inicial e vida e mana cheias com os bônus; carga e recusa do equipamento salvo; item inexistente descartado com uma linha de log e o banco intacto (`Enter_EquipmentItemMissingFromData_IsDroppedWithOneLogLine_WithoutDeletingAnything`) e, junto de outra falha, ainda recusado (`Enter_EquipmentItemMissingFromData_AndAnotherProblem_IsStillUnknown`).
- `tests/Valdren.Tests/GameDataLoaderTests.cs`: `startingEquipment` válido e cada recusa.
- `tests/Valdren.Tests/ProgressionTests.cs`: a subida de nível mantém os bônus.
- `tests/Valdren.Tests/Persistence/EquipmentPersistenceTests.cs` (Testcontainers): salvar e carregar, troca do equipamento inteiro, criação com o equipamento inicial, erro no meio da transação (da cópia e da criação) sem gravação parcial e exclusão em cascata.
