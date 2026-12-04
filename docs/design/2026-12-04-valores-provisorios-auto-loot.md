# Valores provisórios do auto-loot

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores, textos e escolhas da issue #231 (recolher o loot dos monstros automaticamente). Nenhum vai em `data/`: são regras do servidor e textos do cliente, sem arquivo de dados hoje. Ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Server/World/Zone.Loot.cs` (`Zone.GroundLootLifetimeSeconds`), `src/Valdren.Server/World/LootPreferences.cs`, `src/Valdren.Shared/Chat/ChatCommandParser.cs` (`AutoLootCommand`), `src/Valdren.Shared/Chat/ChatClientTexts.cs`, `src/Valdren.Shared/Items/LootTexts.cs` e `src/Valdren.Shared/Quests/QuestTexts.cs`. Como funciona está em `docs/tecnico/2026-12-04-auto-loot.md`.

## O que foi decidido e o que é proposta

- **Decidido pelo Lucas** (2026-12-03, corpo da issue): Valdren é jogo de grinding, e o loot dos monstros vai sozinho ao inventário, sem clique em cada item; o jogador recebe um aviso curto.
- **Decidido por delegação** (2026-12-04, #231, **a revisar**): as escolhas da seção abaixo, registradas como "decidido por delegação, 2026-12-04, #231, a revisar".
- **Proposta** (a tabela de valores): os números e textos para cumprir as duas.

## Escolhas decididas por delegação (a revisar)

- **Inventário cheio:** o que não cabe cai no chão, no tile do monstro, com o aviso "Inventário cheio" no chat (a issue deixava "chão ou corpo" como proposta). Como antes não existia item no chão (a queda se perdia em silêncio), esta tarefa cria o item no chão do dono, que no cliente reaproveita o tipo `Gatherable` (o mesmo desenho e o mesmo clique ou tecla F dos itens de coleta).
- **Ligado por padrão**, com opção para desligar pelo chat (`/recolher`). A opção vale **só para a sessão** (sem coluna no banco): volta a ligada a cada entrada no mundo. Guardar no personagem fica para depois, com migração.
- **Filtro por raridade:** fica para depois.
- **Ouro:** ficava fora, porque não havia moeda no jogo. Desde a #237 (decidido por delegação, 2026-12-04, a revisar; ver `docs/design/2026-12-04-valores-provisorios-lojas.md`), o ouro é o item `ouro` (sem carteira) e entra pelo mesmo ponto único (`DeliverLoot`), com as mesmas regras de destino.
- **Tabela de loot de monstro** (equipamento, materiais): fora; não existe hoje e é mecânica própria. O auto-loot vale para o loot que já existe (as quedas de item de missão) e para o que vier, pelo mesmo ponto. Desde a #239, a tabela mínima (`drops`, só com itens que já existem) sai por ele (ver `docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md`); equipamento e materiais continuam fora.
- **Grupo:** sem regra nova. Cada elegível recebe o próprio sorteio (regra de antes), e o destino segue a preferência dele.
- **Aviso no cliente:** linha no chat (não texto flutuante), porque o chat já tem as linhas de aviso e não pede cena nova do Godot.

## Valores

| Valor | Proposta | Motivo |
| --- | --- | --- |
| Auto-loot padrão | ligado a cada entrada no mundo | Decisão da issue. |
| Comando de chat | `/recolher` (alterna) | Os comandos do chat são em português (`/g`, `/convidar`, `/sair`); não há tela de opções no jogo, e o chat já é o lugar dos comandos. |
| Onde cai o item que não vai ao inventário | tile do monstro morto | É onde o loot "cai"; tile de monstro é sempre livre e fora de saída. |
| Tempo até o item no chão sumir | 120 s (`Zone.GroundLootLifetimeSeconds`) | Dá tempo de abrir espaço no inventário sem deixar itens acumularem na zona. |
| Alcance para pegar | o mesmo do NPC e da coleta (`ZoneOptions.NpcInteractRangeTiles`, 3) | Mesma regra que o jogador já conhece nos itens de coleta. |
| Quem pega | só o dono, por toda a vida do item | A queda de missão é sorteada para cada jogador; dar a outro tiraria a dele. |
| Item pego do chão | vai ao inventário mesmo que a missão já não precise dele | O item é do jogador; recusar faria ele se perder. |
| Texto: recolhido | "Recolhido: {item}." e, com quantidade maior que 1, "Recolhido: {item} ×{n}." | Curto, no tom dos avisos atuais. |
| Texto: inventário cheio | "Inventário cheio: {item} caiu no chão." | Pedido da issue ("aviso no chat"). |
| Texto: desligado | "{item} caiu no chão." | Aviso de onde está o item. |
| Texto: estado | "Recolher automático ligado." / "Recolher automático desligado." | Resposta ao `/recolher`. |
| Texto: recusa do dono | "Este item não é seu." | Novo motivo `GatherRejectReason.NotYours`. |
| Texto: comando desconhecido | "Comando desconhecido: {comando}. Use /g, /convidar, /sair ou /recolher." | Inclui o comando novo. Desde a #236, a lista termina em "/recolher ou /trocar." |
