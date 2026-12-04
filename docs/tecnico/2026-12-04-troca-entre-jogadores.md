# Troca entre jogadores

Data: 2026-12-04

Status: issue #236. O pedido, a janela com dupla confirmação, a troca atômica, os cancelamentos, os itens de missão fora e o log foram **decididos por delegação** no corpo da issue (2026-12-03, a revisar). As escolhas do plano (só itens, sem ouro; equipamento vestido fora; consumíveis dentro; log em texto; gravação conjunta numa transação) foram **decididas por delegação** em 2026-12-04, #236, a revisar. Os números e os textos são **proposta provisória**: `docs/design/2026-12-04-valores-provisorios-troca.md`.

## Resumo

Dois jogadores perto um do outro trocam itens do inventário. Um pede a troca ao outro, pelo botão direito no boneco ("Propor troca") ou por `/trocar <nome>`, e o outro aceita ou recusa. Aceito, abre uma janela dos dois lados: cada um monta a própria oferta. A troca só acontece quando **os dois confirmam** a mesma revisão das ofertas; qualquer mudança de oferta derruba as duas confirmações. A troca cancela se um dos dois se afastar, morrer, entrar em combate, trocar de zona, desconectar ou fechar a janela.

No servidor, a troca é atômica em dois níveis:

1. **Memória (thread do ciclo):** os dois inventários mudam juntos ou nenhum muda (`TradeExchange`).
2. **Banco:** as cópias de salvamento dos dois personagens são gravadas numa única transação, pela gravação conjunta do `CharacterSaver`, e nenhuma gravação individual posterior de um dos dois passa à frente dela.

Cada troca concluída gera uma linha de log no servidor. Itens de missão e equipamento vestido ficam fora.

Desde a #237 (`docs/tecnico/2026-12-04-lojas-de-jogador.md`), o ouro é o item `ouro` (tipo `moeda`) e entra na troca como qualquer item do inventário, sem campo novo no `TradeSetOffer`; e o `TradeExchange.TryExecute` passa pelo caminho geral `TradeExchange.TryApply`, sem mudar de assinatura nem de comportamento.

## Peças

| Peça | Onde | O que faz |
| --- | --- | --- |
| `TradeRules` | `src/Valdren.Shared/Trade/` | Constantes provisórias (alcance 5, prazo 30 s, 10 entradas), `IsTradable`, `NormalizeOffer` e `ValidateOffer`. |
| `TradeExchange` | `src/Valdren.Shared/Trade/` | A troca atômica entre dois `Inventory`. |
| `ClientTradeState` e `TradeTexts` | `src/Valdren.Shared/Trade/` | Espelho da troca no cliente e os textos. |
| `TradeManager` e `ITradeDirectory` | `src/Valdren.Server/Trades/` | Pedidos, trocas abertas, ofertas, revisões, confirmações, execução, cancelamentos e o log. Vive na thread do ciclo, só em memória, como o `PartyManager`. |
| `GameStep` | `src/Valdren.Server/` | Cria o `TradeManager`, entrega as cinco mensagens, cancela na desconexão antes do salvamento e chama a conferência a cada passo. A implementação do diretório (`TradeDirectory`) fica junto do `PartyDirectory`. |
| `CharacterSaver.SubmitTogether` e `ICharacterRepository.SaveSnapshotsAsync` | `src/Valdren.Server/Characters/` | A gravação conjunta numa transação. |
| `TradeWindow` e `TradeRequestDialog` | `client/Screens/` | A janela da troca e o painel do pedido recebido, criados em código. |

## Fluxo

### Pedido

`TradeRequest(EntityId, Name)` de sessão em jogo. Com `EntityId` maior que 0, o alvo é o jogador com essa entidade na mesma zona; com 0, o personagem em jogo com o nome (sem diferença de caixa, como no grupo), em qualquer zona. Sessão fora do jogo é ignorada sem resposta. As recusas vêm nesta ordem, só para quem pediu (`TradeRejected`), sem mudar nada:

1. alvo inexistente ou fora do jogo → `TargetNotFound`;
2. o próprio → `CannotTradeSelf`;
3. quem pede morto → `Dead`;
4. quem pede em combate → `InCombat`;
5. quem pede já em troca ou com pedido pendente, feito ou recebido → `AlreadyTrading`;
6. alvo em outra zona ou a mais de 5 tiles (Chebyshev) → `TooFar`;
7. alvo morto → `TargetDead`;
8. alvo em combate → `TargetInCombat`;
9. alvo em troca → `TargetBusy`;
10. alvo com pedido pendente → `TargetHasRequest`.

Aceito, o pedido fica pendente por 30 s e o alvo recebe `TradeRequestReceived(entidade, nome, 30)`.

### Resposta

`TradeRequestResponse(Accept)`:

- sem pedido pendente → `NoRequest`;
- recusa → quem pediu recebe `TradeClosed(nome, Declined)`;
- aceite → as condições são conferidas de novo: um dos dois morto (`Died`), longe ou em outra zona (`TooFar`) ou em combate (`InCombat`) fecham o pedido com `TradeClosed` aos dois; passando, a troca abre: os dois recebem `TradeOpened(parceiro, nome)` e um `TradeState` vazio com revisão 1.

A expiração (a cada passo, na conferência) manda `TradeClosed(Expired)` aos dois.

### Oferta

`TradeSetOffer(Items)` troca a oferta inteira. Fora de troca → `NotTrading`. A oferta é normalizada (entradas do mesmo id somadas, em ordem ordinal) e validada contra o próprio inventário. As recusas vêm nesta ordem, e a oferta anterior fica:

1. quantidade menor que 1 → `InvalidQuantity`;
2. item inexistente ou de missão → `ItemNotTradable`;
3. mais de 10 entradas distintas → `OfferTooLarge`;
4. total no inventário menor que o oferecido → `NotEnough`.

Só o inventário conta: o equipamento vestido não entra. Oferta aceita (mesmo igual à anterior): a revisão sobe 1, **as duas confirmações caem** e os dois recebem o `TradeState`, cada um com a própria visão (`MyOffer`, `PartnerOffer`, `MyConfirmed`, `PartnerConfirmed`).

### Confirmação e execução

`TradeConfirm(Revision)`: fora de troca → `NotTrading`; revisão diferente da atual → `StaleRevision`, sem mudar nada. Aceita, marca a confirmação de quem mandou e manda o `TradeState` aos dois. Com as duas confirmações na mesma revisão, a troca executa **no mesmo passo**:

1. confere de novo vivos, mesma zona, a até 5 tiles e fora de combate; senão cancela com o motivo;
2. aplica o `TradeExchange`; falha → `TradeClosed(InventoryFull)` ou `TradeClosed(OfferUnavailable)` aos dois, e nenhum inventário muda;
3. sucesso → os `InventorySlotChanged` de cada lado e `TradeClosed(Completed)` aos dois; logo depois, a linha de log e a entrega das duas cópias juntas ao gravador (`SubmitTogether`).

Oferta vazia de um lado é permitida (presente). As duas vazias também: nada muda, sai a linha de log, mas não há gravação conjunta.

### Cancelamento

Os dois lados recebem `TradeClosed`; quem fechou com `Cancelled` e o outro com o motivo. Nenhum cancelamento muda inventário.

- `TradeCancel` (botão "Cancelar" ou Esc): `Cancelled` para quem fechou e `PartnerCancelled` para o outro. Com um pedido feito por ela ainda pendente, retira o pedido com as mesmas mensagens; sem nenhum dos dois → `NotTrading`.
- A cada passo, depois das mortes e das trocas de zona (`TradeManager.Check`): troca aberta com um dos dois morto → `Died`; em outra zona (inclusive a troca de zona) ou a mais de 5 tiles → `TooFar`; em combate → `InCombat`.
- PvP (#238, ver `docs/tecnico/pvp.md`): um golpe de jogador em jogador põe os dois em combate, e a troca aberta de qualquer um deles cai com `InCombat` no mesmo passo, sem mudança no `TradeManager`. Ter karma não impede pedir nem aceitar troca.
- Desconexão → `Disconnected` só para o outro, no mesmo passo, **antes do salvamento** de quem saiu. Os pedidos pendentes da sessão somem; o outro lado de cada um recebe `TradeClosed(Disconnected)`.

## Atomicidade

### Em memória

`TradeExchange.TryExecute` (desde a #237, pelo caminho geral `TryApply`, com os dois lados simétricos) monta cópias dos dois inventários (`Inventory.TryFromEntries(x.ToEntries(), …)`) e aplica nelas `TryExchange(retiradas = a própria oferta, adições = a oferta do outro)`. O espaço liberado pelas retiradas conta para as adições. Só com as duas cópias aceitas o mesmo `TryExchange` é aplicado às instâncias reais, **sem trocar a instância**: a zona e o personagem em jogo compartilham a mesma. Falta de item em qualquer lado → `OfferUnavailable`; o que entra não cabe → `InventoryFull`. Na falha, nenhum dos dois muda.

A troca executa na thread do ciclo, no tratamento do `TradeConfirm`. Qualquer coisa que tire o item do inventário entre a confirmação e a execução (equipar, usar o consumível pela barra ou pelo uso automático) cai no `OfferUnavailable`, sem duplicar. Mover o item dentro do inventário não muda o total e a troca segue.

### No banco

O ciclo nunca chama o banco. A "transação do banco" é a **gravação conjunta**:

- `ICharacterRepository.SaveSnapshotsAsync` grava todas as cópias numa única transação, em ordem crescente de `CharacterId` (evita impasse), com as mesmas tabelas do `SaveSnapshotAsync`: personagem, inventário, equipamento, skills, missões ativas e concluídas e barra de ação. O corpo comum (`WriteSnapshotAsync`) recebe o contexto já em transação. Personagem inexistente → rollback e `false`; erro no meio → rollback e a exceção sobe. Nada fica gravado pela metade.
- O `SaveSnapshotAsync` é o caso de uma cópia, sem mudança de comportamento.
- `CharacterSaver.SubmitTogether` põe o grupo na fila de cada membro. Regras de ordem (detalhes em `docs/tecnico/personagens.md`): a cópia individual que esperava é descartada; a que chega antes de o grupo começar troca a parte daquele personagem; a que chega depois é gravada depois; o grupo começa só com todos os membros livres e grava numa chamada só; `WaitForAsync` de qualquer membro e `FlushAsync` esperam o grupo.
- Falha → até 3 tentativas no total, com 1 s entre elas, com o grupo na frente da fila dos membros; esgotadas, a linha `Troca não gravada: personagens <idA> e <idB>: <tipo do erro>.` e a fila segue normal.
- **Limite que sobra:** se as três tentativas falharem, a troca fica só na memória até as próximas gravações individuais dos dois, como qualquer progresso quando o banco cai. Se o servidor cair antes delas, os dois voltam ao estado da última gravação boa, cada um inteiro: nunca um com o item e o outro também.

No passo, as cópias da troca saem no tratamento do `TradeConfirm`, antes do salvamento da desconexão (que vem depois na fila de comandos) e antes do salvamento da troca de zona (que vem depois do passo do mundo). Os testes `TradeConcurrencyTests` conferem as duas ordens.

### Log

Uma linha por troca concluída, no log do servidor (`Console.Out`, passado ao `GameStep`):

```
Troca concluída: <nomeA> (personagem <idA>) deu [<item> x<q>, ...]; <nomeB> (personagem <idB>) deu [...].
```

## Protocolo, versão 24

| Mensagem | Tag | Sentido | Conteúdo |
| --- | --- | --- | --- |
| `TradeRequest` | 30 | cliente → servidor | `EntityId` (0 para usar o nome), `Name`. |
| `TradeRequestResponse` | 31 | cliente → servidor | `Accept`. |
| `TradeSetOffer` | 32 | cliente → servidor | `Items` (`TradeOfferItem[]`): a oferta inteira. |
| `TradeConfirm` | 33 | cliente → servidor | `Revision` vista. |
| `TradeCancel` | 34 | cliente → servidor | Nada. |
| `TradeRequestReceived` | 153 | servidor → cliente | `RequesterEntityId`, `RequesterName`, `ExpiresInSeconds`; só para o alvo. |
| `TradeOpened` | 154 | servidor → cliente | `PartnerEntityId`, `PartnerName`; para os dois. |
| `TradeState` | 155 | servidor → cliente | `Revision`, `MyOffer`, `PartnerOffer`, `MyConfirmed`, `PartnerConfirmed`; cada lado com a própria visão. Igualdade pelo conteúdo dos arrays. |
| `TradeClosed` | 156 | servidor → cliente | `PartnerName`, `Reason` (`TradeCloseReason`). |
| `TradeRejected` | 157 | servidor → cliente | `Reason` (`TradeRejectReason`); só para quem pediu. |

`TradeOfferItem(ItemId, Quantity)` é `[MemoryPackable]` e fica fora da união. Os enums são `byte`: `TradeCloseReason` (`Unknown` 0, `Completed`, `Cancelled`, `PartnerCancelled`, `Declined`, `Expired`, `TooFar`, `Died`, `InCombat`, `Disconnected`, `InventoryFull`, `OfferUnavailable` 11) e `TradeRejectReason` (`Unknown` 0, `TargetNotFound`, `CannotTradeSelf`, `TooFar`, `TargetBusy`, `AlreadyTrading`, `InCombat`, `Dead`, `TargetHasRequest`, `NoRequest`, `NotTrading`, `ItemNotTradable`, `NotEnough`, `OfferTooLarge`, `InvalidQuantity`, `StaleRevision`, `TargetInCombat`, `TargetDead` 17). Nenhuma tag antiga mudou.

## Cliente

- **Pedido:** item "Propor troca" no menu do botão direito em outro jogador (ao lado de "Convidar para o grupo"), que manda `TradeRequest(entidade, null)`, e `/trocar <nome>` no chat, que manda `TradeRequest(0, nome)`. Os dois põem no chat "Pedido de troca enviado a <nome>.". `/trocar` sem nome dá "Use /trocar <nome>.".
- **Pedido recebido:** `TradeRequestReceived` mostra o painel `TradeRequestDialog` ("<nome> quer trocar com você.", Aceitar e Recusar), logo abaixo do painel do convite de grupo, e a linha de sistema no chat. O painel some ao responder, ao abrir a troca, com `TradeClosed` e sozinho no prazo. Esc não o fecha.
- **Janela:** `TradeOpened` abre a `TradeWindow` (460×320, no centro): duas colunas, "Sua oferta" e "Oferta de <nome>", cada entrada com ícone (`ItemIcons`), nome e quantidade, a marca "Confirmado" de cada lado e os botões "Confirmar" (desligado depois de confirmar a revisão) e "Cancelar". A tela só muda com o `TradeState` do servidor (`ClientTradeState`).
- **Oferecer:** soltar na própria coluna um item arrastado do inventário (`ItemSlotControl.TryReadDrag`, só da área do inventário) oferece a quantidade inteira daquele espaço, somada ao que já está oferecido e limitada ao total do item no inventário conhecido. O clique numa entrada da própria oferta manda a oferta sem ela.
- **Confirmar:** manda `TradeConfirm` com a revisão do último `TradeState`.
- **Fechar:** "Cancelar" ou Esc (logo depois do diálogo de NPC e antes da mira, do diário, do livro de skills, do painel da caça e das janelas de itens) manda `TradeCancel` e fecha a janela na hora.
- **Linhas no chat:** cada `TradeClosed` e cada `TradeRejected` vira uma linha de aviso com o texto de `TradeTexts`.
- **Sessão e zona:** na volta ao login e no `ZoneChange`, o estado da troca é limpo e a janela e o painel somem (o servidor já cancela a troca na troca de zona).
- Os `.uid` dos dois scripts novos (`TradeWindow.cs` e `TradeRequestDialog.cs`) não foram criados na esteira: saem do Godot depois, fora dela, como os anteriores.

### Roteiro manual (para o dono)

Com o servidor e dois clientes abertos, cada um com um personagem na Vila de Tharn, perto um do outro:

1. No cliente A, botão direito no boneco de B → "Propor troca". A vê "Pedido de troca enviado a B."; B vê o painel e a linha "A quer trocar com você.".
2. Em B, "Recusar": A vê "B recusou a troca.". Repetir com `/trocar B` em A e "Aceitar" em B: a janela abre nos dois.
3. Em A, arrastar um item do inventário (tecla I) para "Sua oferta": a entrada aparece em A e em "Oferta de A" em B. Clicar na entrada a tira.
4. Ofertar dos dois lados; A confirma ("Confirmado" do lado de A nos dois); B muda a oferta: as duas marcas somem. Os dois confirmam: os inventários mudam e o chat mostra "Troca com <nome> concluída.". O log do servidor mostra a linha "Troca concluída: ...".
5. Abrir outra troca e: fechar com Esc (A vê "Você cancelou a troca.", B vê "A cancelou a troca."); afastar mais de 5 tiles; entrar em combate; atravessar uma saída de zona. Cada caso fecha a janela com a linha certa e nenhum inventário muda.
6. Tentar ofertar um item de missão: "Esse item não pode ser trocado.".
7. Abrir o Godot e deixar ele gerar os `.uid` de `TradeWindow.cs` e `TradeRequestDialog.cs`; commitar fora da esteira.

## Testes

- `tests/Valdren.Tests/TradeRulesTests.cs`: `IsTradable`, `NormalizeOffer` (junção, ordem, quantidade inválida) e `ValidateOffer` (cada recusa, a ordem e o limite de entradas).
- `tests/Valdren.Tests/TradeExchangeTests.cs`: troca simples, pilhas, presente, espaço liberado usado na adição, inventário cheio de um lado, item faltando, a mesma instância alterada e a soma de cada item mantida.
- `tests/Valdren.Tests/TradeManagerTests.cs`: pedido por entidade e por nome, cada recusa na ordem, aceitar, recusar, expiração, `NoRequest`, oferta e revisão, confirmação que cai, execução com o `SubmitTogether`, a linha de log, cada cancelamento e o item de missão recusado.
- `tests/Valdren.Tests/TradeConcurrencyTests.cs`: revisão velha no mesmo passo, um jogador em duas trocas, dois pedidos para o mesmo alvo, item equipado ou usado depois da confirmação, item movido, troca e desconexão ou troca de zona no mesmo passo; e o `CharacterSaver` com várias threads (ordem por personagem, nunca duas gravações do mesmo personagem ao mesmo tempo, uma chamada só por grupo, substituição antes de começar, gravação depois de começar, espera e novas tentativas).
- `tests/Valdren.Tests/TradeStepTests.cs` (com o `TradeTestWorld`): troca completa pelas mensagens, a gravação conjunta com a barra de ação, distância, morte, combate, troca de zona e desconexão, `/trocar` por nome entre zonas e comandos de sessão fora do jogo.
- `tests/Valdren.Tests/Persistence/TradePersistenceTests.cs` (Testcontainers): os dois numa transação, personagem inexistente, erro no meio e várias trocas entre pares com cópias individuais em paralelo, sem duplicar nem perder item.
- `tests/Valdren.Tests/ClientTradeStateTests.cs` e `tests/Valdren.Tests/TradeTextsTests.cs`: o espelho do cliente e um texto para cada valor dos dois enums.

## O que fica fora

- ~~Ouro e moeda~~: entraram na #237 como o item `ouro`, trocado como qualquer item.
- Itens presos ao personagem (o conceito não existe; entrará em `TradeRules.IsTradable`).
- Escolher parte de uma pilha (campo de quantidade na janela).
- Loja de NPC, leilão e tabela de auditoria das trocas no banco.
