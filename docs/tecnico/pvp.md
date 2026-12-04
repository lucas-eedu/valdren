# PvP: marcação e karma

Data: 2026-12-04

Status: issue #238. O PvP a partir do nível 20 fora das zonas seguras, a marcação de 30 s, o karma e as penalidades dele, a perda normal sem karma, as cores do nome e o aviso de zona segura foram **decididos por delegação** no corpo da issue (2026-12-03, a revisar). As escolhas do plano (ataque forçado pelo menu, grupo, skills de área, revide, karma que não cai ao morrer, NPCs no lugar dos guardas, troca e loja liberadas) foram **decididas por delegação** em 2026-12-04, #238, a revisar. Os números e os textos são **proposta provisória**: `docs/design/2026-12-04-valores-provisorios-pvp.md`.

## Resumo

Fora das zonas seguras, a partir do nível 20, um jogador pode bater em outro, com as regras do Lineage 2:

- Quem bate num jogador fica **marcado** (nome roxo) por 30 s. Atacar ou matar um marcado é livre.
- Quem mata um jogador **não marcado e sem karma** ganha **karma** (nome vermelho). Com karma, os NPCs não atendem, a morte tira o dobro da experiência e tem chance de derrubar um item. O karma cai caçando monstros.
- O cliente pinta o nome de branco, roxo ou vermelho e avisa ao entrar e ao sair de zona segura.

O servidor decide tudo. As regras puras ficam em `src/Valdren.Shared/Pvp/` e são testadas sem rede. O karma é gravado no banco; a marcação vive só em memória.

## Onde está o código

| O quê | Onde |
| --- | --- |
| Status, estado, regras, textos e cores | `src/Valdren.Shared/Pvp/` (`PvpStatus`, `PvpState`, `PvpRules`, `PvpTexts`, `PvpNameColors`) |
| Perda de experiência com multiplicador | `src/Valdren.Shared/Progression/ExperienceRules.cs` (`DeathLoss`, parâmetro `multiplierPercent`) |
| Ataque forçado, quem bate em quem, marcação, karma na morte, `EntityPvpStatus`, item sem dono | `src/Valdren.Server/World/Zone.Pvp.cs` |
| Ataque básico em jogador e envio na visão | `src/Valdren.Server/World/Zone.cs` (`TryAttack`, `SendSpawned`, fase do `Step`) |
| Morte com matador | `src/Valdren.Server/World/Zone.Monsters.cs` (`KillPlayer`) |
| Skill de alvo único em jogador | `src/Valdren.Server/World/Zone.Skills.cs` |
| Recusa do NPC | `src/Valdren.Server/World/Zone.Npcs.cs` |
| Item no chão sem dono | `src/Valdren.Server/World/Zone.Loot.cs` |
| Perda dobrada, queda de item, queda do karma, `KarmaChanged` e salvamento | `src/Valdren.Server/GameStep.cs` |
| Karma no banco | `Characters.Karma` (migração `20261204180000_AddCharacterKarma`), `CharacterSnapshot.Karma`, `EfCharacterRepository` |
| Cliente | `client/EntityAvatar.cs` (`SetPvpStatus`) e `client/Main.cs` |

## Estado de PvP

Cada personagem em jogo tem um `PvpState` (karma e prazo da marcação), a **mesma instância** no `OnlineCharacter` e na entidade da zona, como o inventário. Ele vai no `PlayerCombatant` (parâmetro `Pvp`) e por isso segue na troca de zona e no renascimento, com o prazo no mesmo relógio do ciclo.

- **Karma:** de 0 a 10.000. Vem do banco na entrada e vai na cópia de salvamento.
- **Marcação:** o instante em que vence (`FlaggedUntil`); vale enquanto agora é menor que ele. Começa vazia e nunca é gravada.
- **Status** (`PvpRules.StatusOf`): karma maior que 0 → `Karma`; senão, marcado dentro do prazo → `Flagged`; senão `Normal`.

## Quem pode bater em quem

O ataque básico e as skills de alvo único `inimigo` atingem jogador. A skill de área de jogador continua só em monstros. Um jogador A bate num jogador B se **tudo** vale (`PvpRules.CanAttack`, chamado pela zona em `CanHitPlayer`):

1. a zona não é segura;
2. A e B são jogadores com perfil de combate, vivos e diferentes;
3. A e B têm nível 20 ou mais;
4. A e B não estão no mesmo grupo;
5. B está marcado ou com karma, **ou** A escolheu B pelo `ForceAttack` (o item "Atacar" do menu) e não trocou de alvo depois;
6. o alcance, a linha de visão e o intervalo valem, como no ataque a monstro.

Fora disso, nada acontece: nenhum dano e nenhuma mensagem. A skill em alvo jogador inválido é recusada com o `SkillRejected(InvalidTarget)` de sempre. O `SelectTarget` continua escolhendo jogador sem bater, exceto no item 5, e tira o forçado (o `ClearTarget` também).

O `ForceAttack(entityId)` escolhe o alvo como o `SelectTarget` (zona, visível, diferente do próprio, vivo) e marca o forçado, só para alvo jogador. Alvo inválido é ignorado sem resposta. Se o golpe sai fica com as regras acima, conferidas a cada golpe.

## Golpe em jogador

- Usa o mesmo `DamageCalculator` (ou o `SkillFormulas`) e o mesmo envio do `EntityDamaged`.
- Põe os dois em combate. Com isso, a troca aberta de qualquer um deles é cancelada com `InCombat` no mesmo passo, pelo `TradeManager`, sem mudança nele.
- Põe o alvo em `DamagedSessions`, para o `PlayerStatus` sair no mesmo passo.
- Aplica a marcação (abaixo). Se a vida do alvo chega a 0, ele morre com o atacante como matador.

## Marcação

- Bater em jogador que **não** tem karma marca o atacante por 30 s, renovados a cada golpe. Bater em quem tem karma não marca (`PvpRules.FlagsAttacker`).
- Debuff de skill em jogador conta como golpe. Cura e buff não marcam.
- Quem revida também fica marcado, porque bate em alvo sem karma. Por isso a luta de mão dupla não dá karma a ninguém.
- A marcação some na morte do marcado e ao vencer. A fase da zona logo depois dos efeitos vencidos confere a marcação de cada jogador; quando o status calculado muda, quem vê recebe o `EntityPvpStatus`.

## Karma na morte por jogador

O matador é quem deu o golpe que zerou a vida (ataque básico ou skill).

- O status da vítima é lido **antes** de limpar a marcação dela. Vítima `Normal` dá +100 de karma ao matador (até 10.000). A zona põe o matador em `KarmaChangedSessions` e quem o vê recebe o `EntityPvpStatus(Karma)`. Depois do passo do mundo, o `GameStep` manda o `KarmaChanged` ao matador e **salva** a cópia dele.
- Vítima marcada ou com karma não dá karma.
- A morte da vítima segue a regra de sempre: `EntityDied`, a lista `Deaths`, os monstros a esquecem e a perda pelo `GameStep`. Sem karma, a perda é a normal, inclusive na morte em PvP.

## Penalidades do karma

Valem com karma maior que 0, em **qualquer** morte, por monstro ou por jogador:

- **Perda dobrada:** `ExperienceRules.DeathLoss(…, PvpRules.DeathLossMultiplierPercent(karma))`, o dobro da porcentagem do nível, limitada à experiência atual, sem cair de nível.
- **Item derrubado:** 25% de chance (`PvpRules.ShouldDrop`) de derrubar **um** item, sorteado (`PvpRules.PickDrop`) entre os espaços não vazios do inventário e os ocupados do equipamento, nessa ordem, sem item `missao` nem `moeda` (`PvpRules.CanDropOnDeath`: o `ouro` nunca cai).
  - Item do inventário: sai a pilha inteira do espaço (`Inventory.TryTakeSlot`), com o `InventorySlotChanged`.
  - Item equipado: sai do espaço (`Equipment.TryTake`) e os atributos são recalculados como na troca de equipamento, sem o `EquipmentRejected` de morto; quem vê recebe o `EntityAppearance`.
  - O item vai ao chão no tile da morte, **sem dono** (`Zone.DropFreeLoot`): qualquer jogador pega, e ele some em 120 s (ver `docs/tecnico/2026-12-04-auto-loot.md`). O jogador recebe o `ItemDroppedOnDeath(item, quantidade)`. A cópia salva na morte já sai sem o item.
- **NPCs não atendem:** o `InteractWithEntity` em NPC responde `DialogRejected(Karma)` e não abre diálogo. Item de coleta, item no chão, troca e loja de jogador continuam liberados.
- **O karma cai caçando:** −5 por abate de monstro que dá um `MonsterKill` ao jogador (inclusive a parte de grupo), até 0. Ao mudar, o jogador recebe o `KarmaChanged`; o `GameWorld.RefreshPvpStatus` reenvia o status a quem o vê se ele mudou (ao chegar a 0, `Flagged` se ainda marcado, senão `Normal`). O ouro do abate (#237) não muda.
- O karma **não** cai ao morrer.

## Ordem no passo

Na zona: os efeitos vencidos saem, depois as marcações vencidas (com o `EntityPvpStatus`), o movimento, as skills (dano e debuff em jogador, com a morte e o matador) e os ataques dos jogadores (inclusive em jogador).

No `GameStep`, depois de `GameWorld.Step()`: dano, skills, aprendidas, missões, abates (queda do karma antes da experiência), mortes (perda, queda de item com karma e salvamento), karma dos matadores (`KarmaChanged` e salvamento), trocas de zona e então o `_trades.Check()` e o `_shops.Check()`. A queda do item acontece antes da conferência das trocas; o `TradeExchange` é atômico e confere os inventários de novo na confirmação, então a troca não precisa mudar.

## Trocas e lojas

- **Troca:** o golpe PvP põe os dois em combate e a troca aberta cai com `InCombat` no mesmo passo. Ter karma não impede pedir troca.
- **Loja:** só abre em zona segura (`ShopRejectReason.NotInSafeZone`), onde não há PvP; então dono de loja aberta não é atacado. Ter karma não impede abrir loja nem comprar ou vender numa (a loja é de jogador, não de NPC).
- **Gravação conjunta:** a troca e o negócio de loja gravam as duas cópias juntas (`SubmitTogether` → `SaveSnapshotsAsync`). A cópia leva o karma e a gravação conjunta grava a coluna também.

## Persistência

- Coluna `Characters.Karma` (`integer`, não nula, padrão 0), pela migração `20261204180000_AddCharacterKarma`, a última da lista. O personagem antigo entra com 0.
- `CharacterSnapshot.Karma` vai em toda cópia; `EfCharacterRepository` grava a coluna no `SaveSnapshotAsync` e no `SaveSnapshotsAsync`, e o `LoadedCharacter.Karma` a leva à entrada.
- Gatilhos de salvamento: os de sempre e também logo depois da morte por jogador (o matador) e da queda de item (quem morreu). A queda do karma por monstro vai na próxima cópia.

## Protocolo (versão 26)

`Protocol.Version` subiu de 25 para **26**. Nenhuma tag antiga mudou.

| Mensagem | Tag | Direção | Quem recebe |
| --- | --- | --- | --- |
| `ForceAttack(int EntityId)` | 39 | cliente → servidor | — (alvo inválido é ignorado sem resposta) |
| `EntityPvpStatus(int EntityId, PvpStatus Status)` | 163 | servidor → cliente | área de interesse, inclusive o próprio |
| `KarmaChanged(int Karma)` | 164 | servidor → cliente | só o próprio, na entrada (logo depois do `PlayerStatus`) e a cada mudança |
| `ItemDroppedOnDeath(string ItemId, int Quantity)` | 165 | servidor → cliente | só o próprio |

Enums: `PvpStatus : byte` com `Normal = 0`, `Flagged = 1` e `Karma = 2`; `DialogRejectReason.Karma = 6`. Quem entra na visão de um jogador marcado ou com karma recebe o `EntityPvpStatus` dele logo depois do `EntityAppearance` e do `ShopSign` (se houver).

## Cliente

- O nome de outro jogador fica branco no `Normal`, roxo no `Flagged` e vermelho no `Karma` (`EntityAvatar.SetPvpStatus`, cores do `PvpNameColors`). O próprio nome mantém a cor de sempre no `Normal` e fica roxo ou vermelho nos outros casos. A compensação de luz do nome continua valendo.
- O menu do botão direito sobre outro jogador tem quatro itens: "Convidar para o grupo", "Propor troca", "Ver loja" (ativo só com placa) e "Atacar". O "Atacar" está sempre ativo, envia o `ForceAttack` e marca o alvo local.
- Na troca de zona, sair de uma zona não segura para uma segura mostra "Você entrou numa zona segura."; o contrário mostra "Você saiu da zona segura. Aqui outros jogadores podem atacar." (`PvpTexts.SafeZoneNotice`). Na primeira entrada não aparece aviso.
- O `KarmaChanged` vira linha no chat quando muda ("Seu karma agora é {n}." ou "Seu karma foi limpo."); o da entrada só aparece com karma. O `ItemDroppedOnDeath` vira "Você derrubou {item} x{q} ao morrer.". A recusa do NPC mostra o texto do `Karma` pelo `SkillTexts.DialogRejected`.
- O estado de PvP do cliente é limpo na volta ao login.

### Roteiro manual (para o dono)

Com o servidor no ar e dois clientes de nível 20 (A e B) numa zona de combate (fora da Vila de Tharn):

1. Clicar com o botão direito em B: o menu tem "Convidar para o grupo", "Propor troca", "Ver loja" (apagado) e "Atacar".
2. Em A, escolher B com o clique esquerdo: nada acontece. Escolher "Atacar": A bate em B e o nome de A fica roxo nos dois clientes.
3. Em B, escolher A com o clique esquerdo: B revida e fica roxo. Quem vencer não ganha karma.
4. Esperar 30 s sem bater: os nomes voltam a branco.
5. Em A, "Atacar" B (branco) até a morte: A fica vermelho e vê "Seu karma agora é 100.".
6. Com A vermelho, falar com um NPC: "Ninguém aqui fala com quem carrega sangue inocente.".
7. B mata A (vermelho, sem "Atacar"): A perde o dobro de experiência e, às vezes, vê "Você derrubou … ao morrer." com o item no chão, que B pode pegar.
8. A caça monstros: o karma cai de 5 em 5 até "Seu karma foi limpo." e o nome volta a branco.
9. Atravessar uma saída da Vila para os Campos e voltar: os avisos de saída e entrada da zona segura aparecem no chat.

## Testes

- `tests/Valdren.Tests/PvpRulesTests.cs`: status nos três casos e no limite exato do prazo, `CanAttack` (cada recusa e os aceitos), `FlagsAttacker`, `GivesKarma`, soma com teto e queda com piso, multiplicador da perda, `CanDropOnDeath`, `ShouldDrop` e `PickDrop` com sorteio fixo, `SafeZoneNotice`, textos e cores.
- `tests/Valdren.Tests/PvpZoneTests.cs`: zona segura, nível mínimo, não marcado só com `ForceAttack`, marcado e com karma pelo `SelectTarget`, grupo, `ForceAttack` inválido, `SelectTarget` que tira o forçado, marcação de 30 s renovada e vencida, karma ao matar `Normal` e não ao matar `Flagged` ou `Karma`, revide, skill de alvo único sem a de área, debuff que marca, recusa do NPC, item sem dono, `EntityPvpStatus` para quem passa a ver e troca de zona.
- `tests/Valdren.Tests/PvpStepTests.cs`: perda dobrada, perda normal em PvP sem karma com karma e salvamento do matador, queda do inventário e do equipamento, sorteio que falha, missão e `ouro` que nunca caem, queda do karma caçando com o ouro chegando, `KarmaChanged` na entrada, troca cancelada pelo golpe e pedido de troca com karma.
- `ExperienceRulesTests`, `LootTests`, `MessageCodecTests`, `ProtocolTests` e os de `Persistence` (migração, karma salvo e relido, gravação conjunta).

## O que fica fora

- Guardas que atacam quem tem karma.
- Lista leve da zona para destacar quem tem karma no minimapa (doc da região, linha "Depois do 30").
- Skill de área em jogador.
- Cura que marca quem cura.
- O karma caindo ao morrer e tirar karma com NPC.
- Guildas e guerra de guildas.
