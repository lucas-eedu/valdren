# Valores provisórios da troca entre jogadores

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores, textos e escolhas da issue #236 (troca direta entre jogadores). Nenhum vai em `data/`: são regras do servidor e textos do cliente, sem arquivo de dados hoje. Ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Trade/TradeRules.cs` (alcance, prazo do pedido e tamanho da oferta), `src/Valdren.Server/Characters/CharacterSaver.cs` (`GroupAttempts` e `DefaultGroupRetryDelay`), `src/Valdren.Shared/Chat/ChatCommandParser.cs` (`TradeCommand`) e nos textos de `src/Valdren.Shared/Trade/TradeTexts.cs` e `src/Valdren.Shared/Chat/ChatClientTexts.cs` (`MissingTradeName` e o comando desconhecido). Como funciona está em `docs/tecnico/2026-12-04-troca-entre-jogadores.md`.

## O que foi decidido e o que é proposta

- **Decidido por delegação** (2026-12-03, no corpo da issue, **a revisar**): o pedido pelo botão direito ou por `/trocar`, com aceite ou recusa; a janela dos dois lados com dupla confirmação que cai quando a oferta muda; a troca atômica com transação do banco; o cancelamento por afastamento, morte, combate ou fechamento; os itens de missão e presos fora; o log.
- **Decidido por delegação** (2026-12-04, #236, **a revisar**): as escolhas abaixo.
- **Proposta** (2026-12-04, **a revisar**): a tabela de valores e os textos.

## Escolhas (decididas por delegação, 2026-12-04, #236, a revisar)

- **Ouro:** não existia moeda no jogo; a troca cobria **só itens**. Desde a #237 (decidido por delegação, 2026-12-04, a revisar; ver `docs/design/2026-12-04-valores-provisorios-lojas.md`), o ouro é o item `ouro` (tipo `moeda`) e entra na troca como qualquer item, sem campo novo no `TradeSetOffer`.
- **Itens presos ao personagem:** não existem hoje, e esta issue não cria o conceito. A regra `TradeRules.IsTradable` é o ponto onde ele entrará.
- **Equipamento vestido** não entra; para trocar, o jogador desequipa antes.
- **Consumíveis** (tipo `consumivel`, da #233) entram na troca como qualquer item de inventário. Um consumível oferecido que é usado depois da confirmação (pela barra ou pelo uso automático do macro) cai no caso `OfferUnavailable`, sem duplicar.
- **Macro de caça (#232):** não é pausada pela troca. Se ela levar o personagem para longe ou para combate, a troca cancela pelas regras normais.
- **Registro (log):** uma linha de texto no log do servidor por troca concluída, sem tabela no banco (tabela de auditoria pediria migração e fica para depois).
- **Atomicidade no banco:** o ciclo nunca chama o banco; a "transação do banco" da issue é a gravação conjunta das duas cópias numa transação só (`ICharacterRepository.SaveSnapshotsAsync`). A ordem do `CharacterSaver` garante que nenhuma gravação individual posterior passe à frente dela. Limite: se as três tentativas falharem, a troca fica só na memória até as próximas gravações individuais, como qualquer progresso quando o banco cai.
- **Troca de zona** durante a troca cancela com `TooFar`.
- **Comércio no escopo da base:** o design da base lista "comércio entre jogadores" como fora da base. A troca direta entra por esta issue, por delegação e a revisar; loja de NPC, leilão e moeda continuam fora (a moeda e a loja de jogador entraram depois, na #237).
- **Item movido dentro do inventário** depois da confirmação não cancela a troca: a conta é pelo total de cada item, e a soma se mantém (o teste `OfferedItemMovedInsideTheInventory_StillTrades_WithoutDuplicatingOrLosing` confere).
- **`TradeCancel` com pedido feito e ainda pendente** retira o pedido (quem pediu recebe `Cancelled`, o alvo `PartnerCancelled`).
- **Painel do pedido recebido** fica logo abaixo do painel do convite de grupo, para os dois não se cobrirem.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Alcance do pedido e da troca aberta | 5 tiles (Chebyshev), mesma zona | "Perto" da issue: um pouco além do alcance de NPC (3), para o pedido não falhar por um passo; a mesma regra para manter a troca aberta é fácil de entender. |
| Prazo do pedido | 30 s | Igual ao convite de grupo (`PartyRules.InviteTimeout`). |
| Máximo de entradas distintas por oferta | 10 | Janela legível em 960×540; limita a mensagem. |
| Quem pode pedir | vivo, fora de combate, sem outra troca nem pedido | Pedido da issue (combate e morte cancelam); um pedido e uma troca por vez evitam a mesma pilha em duas trocas. |
| Revisão da oferta na confirmação | o `TradeConfirm` leva a revisão vista; diferente → `StaleRevision` | Impede confirmar uma oferta que mudou no mesmo instante (concorrência). |
| Oferta igual reenviada | sobe a revisão e derruba as confirmações | Regra única e simples: toda oferta aceita derruba. |
| Novas tentativas da gravação conjunta | 3 tentativas, 1 s entre elas | Cobre a falha passageira do banco sem travar a fila do personagem. |
| Cliente: arrastar do inventário | oferece a quantidade inteira do espaço arrastado (somada ao que já está oferecido, até o total do inventário); clique na entrada a tira | Sem campo de quantidade nesta issue; pilha parcial fica para depois. |
| Esc com a janela de troca aberta | cancela a troca; prioridade logo depois do diálogo de NPC | A issue pede que fechar a janela cancele; a troca aberta é a janela mais "viva" depois do diálogo. |
| Janela da troca | 460×320 px, no centro | Cabe com folga em 960×540, com as duas colunas e os botões. |

## Textos

| Uso | Texto |
| --- | --- |
| Menu do botão direito | "Propor troca" |
| Pedido enviado | "Pedido de troca enviado a {nome}." |
| Pedido recebido (painel e chat) | "{nome} quer trocar com você." |
| Botões | "Aceitar", "Recusar", "Confirmar", "Cancelar" |
| Títulos da janela | "Sua oferta" e "Oferta de {nome}" |
| Marca de confirmação | "Confirmado" |
| Dica da janela | "Arraste itens do inventário para cá; clique numa entrada para tirá-la." |
| `Completed` | "Troca com {nome} concluída." |
| `Cancelled` | "Você cancelou a troca." |
| `PartnerCancelled` | "{nome} cancelou a troca." |
| `Declined` | "{nome} recusou a troca." |
| `Expired` | "O pedido de troca expirou." |
| `TooFar` | "A troca foi cancelada: vocês se afastaram." |
| `Died` | "A troca foi cancelada: alguém morreu." |
| `InCombat` | "A troca foi cancelada: alguém entrou em combate." |
| `Disconnected` | "{nome} saiu do jogo." |
| `InventoryFull` | "A troca falhou: inventário cheio." |
| `OfferUnavailable` | "A troca falhou: um item oferecido não está mais no inventário." |
| Recusas (`TradeRejectReason`, na ordem do enum a partir de `TargetNotFound`) | "Jogador não encontrado.", "Você não pode trocar consigo mesmo.", "Longe demais para trocar.", "Esse jogador já está em uma troca.", "Você já está em uma troca.", "Não é possível trocar em combate.", "Não é possível trocar morto.", "Esse jogador já tem um pedido de troca.", "Nenhum pedido de troca.", "Você não está em uma troca.", "Esse item não pode ser trocado.", "Você não tem essa quantidade.", "Oferta grande demais (máximo de 10 itens).", "Quantidade inválida.", "A oferta mudou; confira e confirme de novo.", "Esse jogador está em combate.", "Esse jogador está morto." |
| `/trocar` sem nome | "Use /trocar <nome>." |
| Comando desconhecido | "Comando desconhecido: {comando}. Use /g, /convidar, /sair, /recolher ou /trocar." (desde a #237: "... /trocar ou /loja.", ver `docs/design/2026-12-04-valores-provisorios-lojas.md`) |

Mesmo tom curto dos avisos do grupo e do loot. Nenhum desses valores contradiz o decidido.
