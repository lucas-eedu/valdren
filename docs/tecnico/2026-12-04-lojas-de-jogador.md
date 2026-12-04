# Lojas de jogador e ouro

Data: 2026-12-04

Status: issue #237. Abrir loja de venda ou de compra parado em zona segura, com título sobre a cabeça, comprar pelo clique no personagem com compra atômica, fechar ao mover ou fechar, sem loja offline, a taxa em ouro e o log foram **decididos por delegação** no corpo da issue (2026-12-03, a revisar). As escolhas do plano (ouro como item, fonte de ouro nos monstros, sem reserva, loja imutável, loja de compra pelo arrasto, "Ver loja" no botão direito, `/loja`, pose provisória, log em texto, comércio dentro da base) foram **decididas por delegação** em 2026-12-04, #237, a revisar. Os números e os textos são **proposta provisória**: `docs/design/2026-12-04-valores-provisorios-lojas.md`.

## Resumo

Parado numa zona segura, o jogador abre uma loja de **venda** (oferece itens do inventário por um preço em ouro) ou de **compra** (pede itens e paga em ouro). Escolhe os itens, as quantidades, os preços e um título, que aparece sobre a cabeça do personagem para quem está por perto. Outros jogadores escolhem "Ver loja" no menu do botão direito sobre o personagem, veem a lista e compram (ou vendem, na loja de compra).

Cada negócio é atômico em dois níveis, como a troca da #236:

1. **Memória (thread do ciclo):** os dois inventários mudam juntos ou nenhum muda (`ShopExchange` sobre `TradeExchange.TryApply`).
2. **Banco:** as duas cópias de salvamento vão juntas numa única transação, pela gravação conjunta (`ICharacterSnapshotSink.SubmitTogether`).

Uma taxa em ouro sai de cada negócio e some (sumidouro). Cada negócio gera uma linha de log no servidor. A loja fecha quando o dono se move, fecha, morre, sai do jogo ou esgota tudo. Loja offline fica para depois.

## O ouro

Não havia moeda no jogo. O ouro é um **item do inventário**: `ouro` ("Ouro") em `data/items.json`, do tipo novo `moeda` (`ItemType.Currency`), empilhável até 1.000.000.000, como a adena do Lineage 2. Por ser item:

- não precisa de migração (o inventário já é gravado);
- entra na troca da #236 como qualquer item (`TradeRules.IsTradable` aceita);
- não vai à barra de ação (só consumível vai), não tem ação de clique duplo e nunca fica vermelho;
- tem o ícone provisório `moeda` (`ItemIcons.CurrencyKey`) e a linha "Moeda" na dica;
- o loader aceita `moeda` e continua recusando os campos de equipamento e de consumível fora dos tipos deles.

O servidor não sobe se o `ouro` faltar ou não for `moeda` (`EconomyRules.GoldItemProblem`, mensagem no `Console.Error`, código de saída 5, o mesmo do erro de dados).

### Fonte de ouro

Cada monstro morto dá ouro a quem recebe o abate, pelo ponto único do loot (`Zone.DeliverLoot`, da #231). No laço dos elegíveis do abate, para cada elegível e na mesma ordem, **depois** das missões dele (`OnMonsterKilled`), sai `EconomyRules.GoldShare(nível do monstro, elegíveis, GoldPerMonsterLevel)`:

- `max(1, nível × porNível / elegíveis)`, com `porNível` maior que 0; 0 com `porNível` 0;
- vai ao inventário, ou cai no chão (item só do dono) quando não cabe ou com o auto-loot desligado; sempre com o `ItemLooted` ao dono, com o texto do loot;
- ajudante chamado por chefe não dá ouro (não tem elegível).

`ZoneOptions.GoldPerMonsterLevel` tem padrão **0** (desligado), para os testes de abate não mudarem; menor que 0 é recusado no `Validate`. O `Program.cs` liga com `EconomyRules.GoldPerMonsterLevel` (3, provisório). O ouro não depende de missão; precisa só de o item `ouro` existir.

## Peças

| Peça | Onde | O que faz |
| --- | --- | --- |
| `EconomyRules` | `src/Valdren.Shared/Economy/` | `GoldItemId`, `GoldPerMonsterLevel` (provisório), `GoldShare` e `GoldItemProblem`. |
| `PlayerShopKind` | `src/Valdren.Shared/Shops/` | `Unknown` 0, `Sell` 1, `Buy` 2 (`byte`). |
| `ShopRules` | `src/Valdren.Shared/Shops/` | Constantes provisórias, `NormalizeTitle`, `IsListable`, `ValidateListings`, `Total` e `Tax`. |
| `ShopExchange` | `src/Valdren.Shared/Shops/` | O negócio atômico entre o inventário do dono e o do cliente, nos dois tipos. |
| `TradeExchange.TryApply` | `src/Valdren.Shared/Trade/` | Caminho geral de troca entre dois inventários com retiradas e adições diferentes de cada lado; o `TryExecute` da #236 passa por ele, sem mudar assinatura nem comportamento. |
| `ClientShopState` e `ShopTexts` | `src/Valdren.Shared/Shops/` | Espelho no cliente (montagem, loja vista e placas) e os textos. |
| `PlayerShopManager` e `IShopDirectory` | `src/Valdren.Server/Shops/` | Lojas abertas, abertura, consulta, negócios, fechamento e o log. Vive na thread do ciclo, só em memória, como o `TradeManager`. |
| `Zone.SetShopSign` e `GameWorld.SetShopSign` | `src/Valdren.Server/World/` | A placa na entidade do jogador e o `ShopSign` a quem vê o tile. |
| `GameStep` | `src/Valdren.Server/` | Cria o `PlayerShopManager` (com o `ShopDirectory` aninhado), entrega as quatro mensagens, fecha a loja no movimento e na desconexão e chama a conferência a cada passo. |
| `ShopSetupWindow` e `ShopWindow` | `client/Screens/` | A montagem da loja própria e a loja vista, criadas em código. |

## Fluxo

### Abrir

PvP (#238, ver `docs/tecnico/pvp.md`): ter karma não impede abrir loja nem comprar ou vender numa (a loja é de jogador, não de NPC). Como a loja só abre em zona segura, onde não há PvP, o dono de loja aberta não é atacado.

`ShopOpen(Kind, Title, Listings)` de sessão em jogo; fora do jogo é ignorado sem resposta. As recusas vêm por `ShopRejected`, só a quem pediu, sem mudar nada, nesta ordem:

1. tipo inválido (`Unknown` ou fora do enum) → `InvalidKind`;
2. morto → `Dead`;
3. zona não segura (`Zone.IsSafe`) → `NotInSafeZone`;
4. em combate → `InCombat`;
5. já tem loja aberta → `AlreadyOpen`;
6. em troca ou com pedido de troca pendente, feito ou recebido (`TradeManager.IsBusy`) → `Busy`;
7. título inválido depois de aparado (vazio, mais de 24 caracteres ou com caractere de controle) → `InvalidTitle`;
8. nenhuma entrada → `NoListings`; mais de 8 → `TooManyListings`;
9. quantidade menor que 1 → `InvalidQuantity`;
10. preço unitário menor que 1 ou maior que 10.000.000 → `InvalidPrice`;
11. preço × quantidade de uma entrada maior que 1.000.000.000 → `TotalTooHigh`;
12. item inexistente, de missão ou o próprio ouro → `ItemNotTradable`;
13. o mesmo item em duas entradas → `DuplicateItem`;
14. venda: total do item no inventário menor que o listado → `NotEnough`;
15. compra: ouro no inventário menor que a soma de preço × quantidade de todas as entradas → `NotEnoughGold`.

Cada regra de 9 a 15 é conferida em todas as entradas antes da próxima. Aceita: a loja ganha um id novo (crescente, por abertura), o dono recebe o `ShopContents` e quem vê o tile (inclusive o dono) recebe o `ShopSign(entidade, tipo, título)`. Quem entra na visão depois recebe o `ShopSign` logo depois do `EntityAppearance`.

A abertura **não reserva nada**: o inventário do dono continua livre, e cada negócio confere de novo.

### Ver

`ShopView(OwnerEntityId)`. A loja é achada pelo id da entidade do dono (único no servidor):

- entidade sem loja → `ShopNotFound`;
- a própria → o dono recebe o próprio `ShopContents`;
- outra zona ou a mais de 5 tiles (Chebyshev) → `TooFar`;
- senão, `ShopContents(entidade, id da loja, tipo, título, nome do dono, entradas com o que resta)`. Entradas esgotadas vão com quantidade 0, para os índices não mudarem.

### Negociar

`ShopDeal(OwnerEntityId, ShopId, ListingIndex, Quantity, UnitPrice)`. As recusas vêm por `ShopRejected`, nesta ordem, sem mudar nada:

1. quantidade menor que 1 → `InvalidQuantity`;
2. entidade sem loja → `ShopNotFound`;
3. id da loja diferente, índice fora da lista ou preço diferente do atual → `ShopChanged`, seguido do `ShopContents` atual;
4. o próprio dono → `OwnShop`;
5. cliente morto → `Dead`; em combate → `InCombat`;
6. outra zona ou a mais de 5 tiles → `TooFar`;
7. quantidade maior que o que resta → `SoldOut`, seguido do `ShopContents` atual.

Depois das recusas, o negócio executa no mesmo passo:

- **Valores:** total = preço × quantidade; taxa = 2% do total, para baixo; quem entrega o item recebe total − taxa (sem adição se der 0); quem paga perde o total.
- **Venda:** o dono entrega o item e recebe o ouro; o cliente paga e recebe o item. **Compra:** o contrário.
- **Falhas** (`ShopRejected`, nenhum inventário muda), nesta ordem: cliente sem o ouro → `NotEnoughGold`; cliente sem o item (compra) → `NotEnough`; dono sem o item ou sem o ouro → `OwnerUnavailable`; inventário cheio do cliente → `InventoryFull`; do dono → `OwnerInventoryFull`.
- **Sucesso**, em ordem:
  1. os `InventorySlotChanged` do cliente e do dono, e o que resta da entrada cai;
  2. `ShopDealCompleted(entidade do dono, item, quantidade, total, taxa, nome do outro, souDono)` aos dois;
  3. o `ShopContents` atualizado ao cliente e ao dono;
  4. a linha de log;
  5. a entrega das duas cópias juntas ao gravador (`SubmitTogether`), no mesmo passo;
  6. se todas as entradas chegaram a 0, a loja fecha com `Completed`.

Como os comandos são tratados em ordem na thread do ciclo, dois clientes que pedem a última unidade no mesmo passo nunca duplicam: o primeiro na ordem leva e o segundo recebe `SoldOut`.

### Fechar

- `ShopClose()` sem loja → `ShopNotFound`. Com loja → `ShopClosed(Closed)` ao dono.
- `MoveIntent` com direção diferente de `None` → `ShopClosed(Moved)`, **antes** de o movimento ser entregue à zona; o movimento segue normal.
- A cada passo, depois das mortes e das trocas de zona (`PlayerShopManager.Check`, logo depois do `TradeManager.Check`): dono morto → `Died`; fora da zona da loja → `Moved`.
- Todas as entradas esgotadas → `Completed`.
- Desconexão: fecha sem mensagem ao dono, antes do salvamento dele.
- Em todo fechamento, quem vê o tile recebe o `ShopSign` vazio (título `""`, tipo `Unknown`). Nenhum fechamento muda inventário.

A placa fica só na entidade da zona: a troca de zona e o renascimento criam outra entidade, sem placa.

## Atomicidade e taxa

### Em memória

`TradeExchange.TryApply(a, retiradasA, adiçõesA, b, retiradasB, adiçõesB, gameData)` monta cópias dos dois inventários (`Inventory.TryFromEntries`), aplica `TryExchange` em cada cópia (A antes de B) e, se as duas passam, aplica o mesmo cálculo nas instâncias reais, sem trocar a instância. Devolve sucesso, qual lado falhou com o motivo do inventário (`InventoryRejectReason`) e os espaços mudados de cada lado. O caminho geral existe porque na loja quem recebe o ouro recebe o total menos a taxa, e não o mesmo que o outro deu. O `TryExecute` da troca passa por ele com os dois lados simétricos.

`ShopExchange.TryExecute` confere antes quem paga e quem entrega (cliente primeiro) e então chama o `TryApply` com o cliente no lado A, para o inventário cheio do cliente vir antes do do dono. A taxa some: a soma de cada item entre os dois é a mesma antes e depois, e o ouro antes é o ouro depois mais a taxa (os testes conferem).

### No banco

O mesmo da troca: o ciclo nunca chama o banco; as duas cópias saem juntas pelo `SubmitTogether` no tratamento do `ShopDeal`, antes do salvamento da desconexão que vier depois na fila de comandos. Detalhes da gravação conjunta em `docs/tecnico/2026-12-04-troca-entre-jogadores.md` e `docs/tecnico/personagens.md`.

### Log

Uma linha por negócio, no log do servidor (`Console.Out`, passado ao `GameStep`):

```
Negócio na loja de <dono> (personagem <id>): <vendedor> (personagem <id>) vendeu <item> x<q> a <comprador> (personagem <id>) por <total> de ouro (taxa <t>).
```

Na loja de venda o vendedor é o dono; na de compra, o cliente.

## Protocolo, versão 25

| Mensagem | Tag | Sentido | Conteúdo |
| --- | --- | --- | --- |
| `ShopOpen` | 35 | cliente → servidor | `Kind`, `Title`, `Listings` (`ShopListing[]`). Igualdade pelo conteúdo do array. |
| `ShopClose` | 36 | cliente → servidor | Nada. |
| `ShopView` | 37 | cliente → servidor | `OwnerEntityId`. |
| `ShopDeal` | 38 | cliente → servidor | `OwnerEntityId`, `ShopId`, `ListingIndex`, `Quantity`, `UnitPrice`. |
| `ShopSign` | 158 | servidor → cliente | `EntityId`, `Kind`, `Title`; a quem vê o tile; título vazio desliga. |
| `ShopContents` | 159 | servidor → cliente | `OwnerEntityId`, `ShopId`, `Kind`, `Title`, `OwnerName`, `Listings` (o que resta). Igualdade pelo conteúdo do array. |
| `ShopClosed` | 160 | servidor → cliente | `Reason` (`ShopCloseReason`); só ao dono. |
| `ShopRejected` | 161 | servidor → cliente | `Reason` (`ShopRejectReason`); só a quem pediu. |
| `ShopDealCompleted` | 162 | servidor → cliente | `OwnerEntityId`, `ItemId`, `Quantity`, `Total`, `Tax`, `OtherName`, `IsOwner`; aos dois lados. |

`ShopListing(ItemId, Quantity, UnitPrice)` é `[MemoryPackable]` e fica fora da união. Os enums são `byte`: `PlayerShopKind` (`Unknown` 0, `Sell` 1, `Buy` 2), `ShopCloseReason` (`Unknown` 0, `Closed`, `Moved`, `Died`, `Completed` 4) e `ShopRejectReason` (`Unknown` 0, `InvalidKind`, `Dead`, `NotInSafeZone`, `InCombat`, `AlreadyOpen`, `Busy`, `InvalidTitle`, `NoListings`, `TooManyListings`, `InvalidQuantity`, `InvalidPrice`, `TotalTooHigh`, `ItemNotTradable`, `DuplicateItem`, `NotEnough`, `NotEnoughGold`, `ShopNotFound`, `TooFar`, `ShopChanged`, `OwnShop`, `SoldOut`, `OwnerUnavailable`, `InventoryFull`, `OwnerInventoryFull` 24). Os itens ganham o tipo `moeda`. Nenhuma tag antiga mudou.

## Cliente

- **`/loja`:** sem loja aberta, abre a montagem (`ShopSetupWindow`); com a própria loja aberta (placa na própria entidade), pede o conteúdo dela (`ShopView` da própria entidade) e a janela do dono abre com a resposta.
- **Montagem:** tipo (venda ou compra), título, e a lista das entradas com ícone, nome, quantidade e preço (`SpinBox`) e o botão de tirar. Soltar um item arrastado do inventário acrescenta a quantidade inteira daquele espaço (somada à da entrada do mesmo item, até o total do inventário conhecido), com preço 1. Na loja de compra o item também entra pelo arrasto. "Abrir loja" manda o `ShopOpen`; a janela fecha quando o conteúdo da própria loja chega, e a montagem é esquecida.
- **Placa:** cada `ShopSign` liga ou desliga um rótulo com o título acima do nome do boneco, dourado na venda e azul claro na compra. O `EntityDespawned` esquece a placa (ela volta com o próximo `ShopSign`).
- **Pose:** qualquer jogador com placa aparece sentado no chão (quadro 0 da folha `sit`), virado para o sul, para todos que o veem; volta ao normal quando a placa sai. Capa, escudo e armas somem com ele sentado, porque não têm a folha `sit`. Andar fecha a loja no servidor (#272).
- **Ver loja:** o item "Ver loja" do menu do botão direito sobre outro jogador fica ativo só quando ele tem placa; manda `ShopView`. A `ShopWindow` mostra título, tipo e dono, e cada entrada com ícone, nome, "Restam {n}" (ou "Esgotado") e o preço; para o cliente, a quantidade (`SpinBox`) e "Comprar" (ou "Vender", na loja de compra), que manda o `ShopDeal` com o id da loja, o índice e o preço vistos. Para o dono, a mesma janela mostra o que resta e o botão "Fechar loja".
- **Linhas no chat:** cada `ShopRejected`, `ShopClosed` e `ShopDealCompleted` vira uma linha com o texto de `ShopTexts`; a placa vazia da loja vista fecha a janela com "A loja fechou.".
- **Esc** fecha as janelas de loja (não a loja), logo depois da janela de troca.
- **Sessão e zona:** na volta ao login e no `ZoneChange`, o estado é limpo e as janelas somem.
- Os `.uid` dos dois scripts novos (`ShopSetupWindow.cs` e `ShopWindow.cs`) e o `.import` do `moeda.png` não foram criados na esteira: saem do Godot depois, fora dela.

### Roteiro manual (para o dono)

Com o servidor e dois clientes abertos, cada um com um personagem na Vila de Tharn, perto um do outro:

1. Em A, caçar alguns monstros fora da vila: cada abate dá ouro (linha do loot e o ícone âmbar no inventário). Passar ouro a B pela troca, se precisar.
2. Em A, na vila, digitar `/loja`: a montagem abre. Arrastar um item do inventário, ajustar quantidade e preço, escrever o título e clicar "Abrir loja". O título aparece sobre a cabeça de A nos dois clientes, e A fica sentado no chão, virado para o sul, nos dois clientes.
3. Em B, botão direito em A → "Ver loja": a janela mostra a lista. Comprar 1: os inventários mudam, os dois veem a linha do negócio no chat e o log do servidor mostra "Negócio na loja de ...".
4. Comprar até esgotar: a loja fecha ("Tudo negociado: a loja fechou." em A, "A loja fechou." em B) e o título some.
5. Abrir de novo e andar com A: "A loja fechou porque você se moveu.". Tentar abrir fora da vila: "Lojas só em zona segura.".
6. Abrir uma loja de compra em A (arrastando um item que ele já tem como modelo) e vender a ela por B.
7. Abrir o Godot e deixar ele gerar os `.uid` de `ShopSetupWindow.cs` e `ShopWindow.cs` e o `.import` de `client/assets/provisorio/icones/moeda.png`; commitar fora da esteira.

## Testes

- `ShopRulesTests`: título, cada recusa de `ValidateListings` na ordem nos dois tipos, taxa e total em `long`.
- `ShopExchangeTests`: negócio nos dois tipos, taxa, cada falha de um lado sem mudar nenhum, as mesmas instâncias e a conservação (itens e ouro + taxa).
- `PlayerShopManagerTests`: abertura e cada recusa, conteúdo, placa, `ShopView`, negócio e cada recusa (com `ShopChanged` e `SoldOut`), fechamento automático, log, `SubmitTogether` e fechamento pelo dono, por movimento, morte, troca de zona e desconexão.
- `ShopStepTests`: pelo `GameStep`, com a vila segura: abrir, ver, comprar e fechar; loja de compra; mover fecha e o movimento segue; desconexão do dono; fora da zona segura; em troca; dono sem o item; dois clientes pela última unidade; negócio e desconexão no mesmo passo; placa depois do `EntityAppearance`; comandos de sessão fora do jogo.
- `GoldDropTests`: ouro do abate ao inventário depois da queda de missão, divisão em grupo, inventário cheio, auto-loot desligado, padrão 0 e `Validate`.
- `EconomyRulesTests`, `ClientShopStateTests` e `ShopTextsTests`: a divisão, a conferência do item de ouro, o espelho do cliente e um texto para cada valor dos enums.
- `TradeExchangeTests` ganhou o `TryApply` geral; `TradeManagerTests`, o `IsBusy` público.

## O que fica fora

- Loja offline (a loja fecha quando o dono sai do jogo).
- Catálogo de todos os itens para a loja de compra (hoje o item entra pelo arrasto de um que o dono já tem).
- Editar a loja aberta (fecha e abre de novo).
- Botão no HUD para abrir a loja.
- Tabela de auditoria dos negócios no banco.
- Loja de NPC e leilão.
