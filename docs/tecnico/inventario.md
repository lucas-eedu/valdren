# Inventário (itens no servidor)

Data: 2026-12-02

Status: tarefa 5.1 de `docs/tecnico/2026-12-01-plano-primeiro-entregavel.md`. Aplica os itens 7 (banco fora do ciclo, EF Core) e 9 (dados em `data/`) do plano técnico, **decididos**. O tamanho do inventário e os itens de exemplo são **proposta provisória** (ver `docs/design/2026-12-02-valores-provisorios-itens.md`).

Fica fora desta tarefa: telas (5.4), largar item no chão, comércio, drops e consumíveis (a troca direta entre jogadores entrou depois, na #236; ver abaixo). Equipar e desequipar estão em `docs/tecnico/equipamento.md` (tarefa 5.2).

Consumíveis (#233): o tipo `consumivel` (`ItemType.Consumable`) restaura vida e mana. O pedido `UseItem(itemId)`, do clique duplo no inventário ou da barra de ação, tira **uma** unidade pelo `Inventory.TryRemove` (da primeira pilha encontrada), manda os `InventorySlotChanged` dos espaços mudados e o `ItemUsed`; a recusa (`ItemUseRejected`) não gasta nada. O consumível pode ser arrastado do inventário para a barra (só ele: equipamento e item de missão não entram). Regras em `docs/tecnico/barra-de-acao.md`. Continuam fora: largar item no chão, comércio, loja e drop de consumível pelos monstros.

Troca entre jogadores (#236): a troca direta usa o `TradeExchange` (`src/Valdren.Shared/Trade/`), que faz a conta primeiro em cópias dos dois inventários (`TryFromEntries(ToEntries())`) e só então aplica o mesmo `TryExchange` (retiradas = a própria oferta, adições = a oferta do outro) às instâncias reais: os dois mudam juntos ou nenhum muda (`InventoryFull` ou `OfferUnavailable`). Só itens do inventário entram (o equipamento vestido não), e item de missão fica fora. Ver `docs/tecnico/2026-12-04-troca-entre-jogadores.md`. Continuam fora: largar item no chão, loja de NPC e leilão.

Ouro e lojas de jogador (#237, decidido por delegação, a revisar): o ouro é o item `ouro` ("Ouro"), do tipo `moeda` (`ItemType.Currency`), empilhável até 1.000.000.000. Fica no inventário como qualquer item (sem migração nem coluna nova), entra na troca, não vai à barra de ação e não tem ação de clique duplo. Os monstros dão ouro a quem recebe o abate, pelo ponto único do loot. A loja de jogador negocia itens por ouro entre dois inventários pelo `ShopExchange`, sobre o caminho geral `TradeExchange.TryApply` (retiradas e adições diferentes de cada lado, porque quem recebe o ouro recebe o total menos a taxa). Ver `docs/tecnico/2026-12-04-lojas-de-jogador.md`. Continuam fora: largar item no chão, loja de NPC e leilão.

Recolhimento automático (#231): o loot de monstro (as quedas de item de missão e, desde a #237, o ouro) vai sozinho ao inventário pelo `TryAdd`; o que não cabe, ou tudo com o auto-loot desligado (`/recolher`), cai no chão como item só do dono, que o pega depois. O jogador continua sem poder largar item no chão. Ver `docs/tecnico/2026-12-04-auto-loot.md`.

## Itens

Os itens são dados do jogo, em `data/items.json` (formato em `docs/tecnico/formato-de-dados.md`). O `GameData` responde `TryGetItem(id)` com comparação exata. Cada item tem tipo (`equipamento`, `missao`, `consumivel` ou `moeda`), se empilha e a pilha máxima (`maxStack`: 1 sem pilha, pelo menos 2 com pilha). Equipamento nunca empilha.

## Regras do inventário

Classe pura `Inventory` em `src/Valdren.Shared/Items/`, sem rede nem banco. No servidor, só a thread do ciclo mexe nela. Toda operação recusada deixa o inventário exatamente como estava, e a operação aceita devolve os espaços que mudaram, em ordem crescente (`InventoryChange.ChangedSlots`).

- **Espaços:** 30 (`Inventory.SlotCount`, PROVISÓRIO), numerados de 0 a 29. Cada espaço está vazio ou tem um item com quantidade entre 1 e o `maxStack` do item.
- **Dar** (`TryAdd(itemId, quantidade)`): a quantidade precisa ser pelo menos 1 (`InvalidQuantity`) e o item precisa existir (`UnknownItem`). Primeiro completa as pilhas do mesmo item, na ordem dos espaços; depois ocupa os espaços vazios, na ordem, com pilhas de até `maxStack`. Se a quantidade inteira não cabe, recusa com `Full` **sem mudar nada**: nem as pilhas parciais que caberiam uma parte são completadas.
- **Tirar** (`TryRemove(itemId, quantidade)`): quantidade pelo menos 1. Se o total do item no inventário é menor que a quantidade, recusa com `NotEnough` sem mudar nada. Senão tira dos espaços do item do último para o primeiro, esvaziando os que chegam a 0.
- **Trocar** (`TryExchange(retiradas, adições)`, tarefa 6.3, usada na entrega de missão): operação atômica que aplica as retiradas (regra do `TryRemove`), na ordem, e depois as adições (regra do `TryAdd`), na ordem, sobre o estado atual; o espaço liberado pelas retiradas conta para as adições. Se qualquer passo falha, o inventário volta exatamente ao que era e a recusa traz o motivo do passo (`NotEnough`, `Full`, `UnknownItem` ou `InvalidQuantity`). No sucesso, `ChangedSlots` traz os espaços cujo conteúdo **final** difere do inicial, em ordem crescente e sem repetição (um espaço que sai e volta igual não conta). Listas vazias: sucesso sem mudança.
- **Mover** (`TryMove(de, para)`): os dois espaços de 0 a 29 (`InvalidSlot`), diferentes (`SameSlot`) e a origem ocupada (`EmptySource`); senão recusa sem mudar nada.
  - Destino vazio: o conteúdo passa para lá.
  - Destino com o mesmo item empilhável e espaço na pilha: junta até `maxStack`, e o que sobra fica na origem (a origem esvazia se tudo coube).
  - Destino com o mesmo item empilhável e a pilha cheia: troca os dois espaços.
  - Destino com outro item, ou com o mesmo item não empilhável: troca os dois espaços. Trocar dois conteúdos iguais é aceito e não muda nenhum espaço.
- **Carga e cópia:** `Inventory.TryFromEntries(entradas, gameData, …)` monta o inventário a partir das entradas salvas (`InventoryEntry(Slot, ItemId, Quantity)`) e recusa o conjunto inteiro no primeiro problema. As mensagens são: `item 'x' no espaço N não existe em items.json`, `espaço N fora do intervalo 0 a 29`, `espaço N repetido` e `quantidade Q do item 'x' no espaço N fora de 1 a M`. `ToEntries()` devolve só os espaços ocupados, em ordem de espaço.

## Protocolo (desde a versão 10)

| Mensagem | Tag | Sentido | Conteúdo |
| --- | --- | --- | --- |
| `MoveInventoryItem` | 12 | cliente → servidor | `FromSlot`, `ToSlot`. |
| `InventoryState` | 120 | servidor → cliente | `SlotCount` (30) e `Slots`: só os espaços ocupados (`InventorySlotState(Slot, ItemId, Quantity)`), em ordem de espaço. |
| `InventorySlotChanged` | 121 | servidor → cliente | `Slot`, `ItemId`, `Quantity`; espaço vazio vai com `ItemId` vazio (`""`) e `Quantity` 0. |

- Ao entrar no mundo, o cliente recebe o `InventoryState` logo depois do `PlayerStatus`.
- `MoveInventoryItem` de sessão em jogo aplica o `TryMove` e envia um `InventorySlotChanged` por espaço mudado. Pedido inválido (espaço fora do intervalo, origem vazia, origem igual ao destino) é ignorado sem resposta, como o `RespawnRequest` fora de hora.
- Mover não salva na hora: a cópia sai nos gatilhos de sempre (ver `docs/tecnico/personagens.md`).
- Desde a tarefa 5.4, o cliente usa o `InventoryState` e o `InventorySlotChanged` na janela de inventário (tecla I); ver `docs/tecnico/telas-de-itens.md`.

## Carga ao entrar

`CharacterService.EnterAsync` espera as gravações pendentes do personagem (`CharacterSaver.WaitForAsync`) e só então lê o inventário (`ICharacterRepository.LoadInventoryAsync`, em ordem de espaço).

Desde a #222 (decidido por delegação, 2026-12-03, a revisar), a entrada cujo item não existe mais em `data/items.json` é **descartada**, com uma linha de log por entrada (`Item '<id>' do espaço <N> do inventário do personagem <id> descartado: não existe em data/items.json.`), sem recusar a entrada: tirar um item de `data/` não pode trancar o personagem. Nada é apagado do banco na entrada; o `LoadedCharacter` leva a lista já filtrada, e a próxima gravação do personagem troca as linhas (como nas skills e nas missões descartadas).

O resto é conferido com `Inventory.TryFromEntries` contra o `GameData`. As outras falhas (espaço fora do intervalo, espaço repetido, quantidade fora de 1 a `maxStack`) **continuam recusando** a entrada com `RejectReason.Unknown` e uma linha de log (`Entrada recusada do personagem <id>: inventário inválido: <problema>.`): descartá-las em silêncio faria a próxima gravação apagar o item do banco. O inventário filtrado vai ao ciclo no `LoadedCharacter.Inventory` e também recalcula o progresso dos objetivos `coletar` das missões ativas. O `GameStep` monta o `Inventory` do personagem em jogo (`OnlineCharacter.Inventory`); se mesmo assim a carga falhar ali, a sessão é fechada sem entrar, como na classe ou no nível inválidos.

## Gravação

A cópia de salvamento (`CharacterSnapshot`) leva o inventário inteiro, como array montado no ciclo, e também o equipamento (ver `docs/tecnico/equipamento.md`), gravado na mesma transação. `EfCharacterRepository.SaveSnapshotAsync` grava tudo numa **única transação**:

1. `BeginTransactionAsync`;
2. `ExecuteUpdateAsync` do personagem; com 0 linhas (personagem inexistente), faz o rollback e devolve `false` sem criar nenhuma linha de item;
3. `ExecuteDeleteAsync` de todas as linhas de `CharacterItems` do personagem;
4. `AddRange` das entradas da cópia e `SaveChangesAsync`;
5. `CommitAsync`.

Qualquer exceção desfaz tudo: o descarte da transação sem commit faz o rollback. O erro sobe para o `CharacterSaver`, que já registra a falha. O teste com erro no meio (duas entradas no mesmo espaço) prova que o personagem e o inventário continuam os da última gravação boa.

Tabela `CharacterItems` (migração `20261202160000_AddCharacterItems`): `CharacterId`, `Slot`, `ItemId` (até 64, `ItemIdMaxLength`, PROVISÓRIO) e `Quantity`, com chave primária `(CharacterId, Slot)` e chave estrangeira para `Characters` com exclusão em cascata. Ver `docs/tecnico/banco.md`.

## Testes

- `tests/Valdren.Tests/InventoryTests.cs`: dar, tirar, trocar (`TryExchange`), mover e a carga, sem rede nem banco, com os itens reais.
- `tests/Valdren.Tests/ItemDataLoaderTests.cs`: carga e cada recusa de `items.json`.
- `tests/Valdren.Tests/CharacterServiceTests.cs`: carga ao entrar. Item inexistente descartado com uma linha de log e o banco intacto (`Enter_InventoryItemMissingFromData_IsDroppedWithOneLogLine_WithoutDeletingAnything`); item inexistente junto de outra falha continua recusado (`Enter_InventoryItemMissingFromData_AndAnotherProblem_IsStillUnknown`); o `coletar` recalculado pelo inventário filtrado (`Enter_CollectProgress_IsRecalculatedFromTheFilteredInventory`); e as outras falhas recusando (`Enter_InvalidSavedInventory_IsUnknownAndLoggedWithoutDeletingAnything`).
- `tests/Valdren.Tests/InventoryStepTests.cs`: `InventoryState` ao entrar, `MoveInventoryItem` com as mudanças, pedido inválido sem resposta e a cópia com o inventário.
- `tests/Valdren.Tests/Persistence/InventoryPersistenceTests.cs` (Testcontainers): salvar e carregar, troca do inventário inteiro, erro no meio da transação sem gravação parcial e personagem inexistente.
