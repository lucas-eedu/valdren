# Valores provisórios da caminhada automática

Data: 2026-12-04

Status: **proposta provisória, a revisar pelo Lucas.** Valores e textos da issue #228 (caminhar sozinho até o objetivo da missão com duplo clique). Nenhum é número de balanceamento nem conteúdo de `data/`: ficam em constantes marcadas `PROVISÓRIO` em `src/Valdren.Shared/Navigation/`, `src/Valdren.Shared/Quests/QuestDestinations.cs`, `client/AutoWalkMarker.cs` e `client/Minimap.cs`. Como funciona está em `docs/tecnico/caminhada-automatica.md`.

## O que foi decidido e o que é proposta

- **Decidido pelo Lucas** (corpo da issue, 2026-12-03): o duplo clique numa missão, no rastreador ou no diário, faz o personagem caminhar sozinho até o objetivo atual (NPC com quem falar ou a quem entregar, área dos monstros, área dos coletáveis ou o `local` de `ir_ate`), inclusive atravessando zonas, por passos normais que o servidor valida, sem teleporte.
- **Por delegação** (comentário "Missão: decisão", 2026-12-03):
  1. chegando ao NPC, o **diálogo abre sozinho**, pelo mesmo pedido da tecla F (decidido por delegação, a revisar);
  2. na área de monstros (e de coletáveis), o personagem **para na borda**, sem atacar nem pegar nada sozinho; atacar fica com o auto-farm, #232 (decidido por delegação, a revisar);
  3. **clicar no chão** do mapa também anda até o ponto pelo mesmo A* (decidido por delegação, a revisar).
- **Proposta** (esta tabela): os valores abaixo, para cumprir as decisões.

## Valores

| Valor | Proposta | Onde | Motivo |
| --- | --- | --- | --- |
| Limite de expansão do A* da caminhada | a grade inteira (`Width × Height`, 9.216 numa zona de 96×96) | `AutoWalker` | O destino pode estar do outro lado da zona; o 1.024 dos monstros não chega lá. Custo pequeno, uma vez por início ou recálculo |
| Área ao lado do NPC | `Around(npc, 1)` | `QuestDestinations.NpcAreaRadius` | "Um tile livre adjacente ao NPC" (issue); fica dentro do alcance de conversa (3 tiles) |
| Busca do boneco NPC na chegada | a até 1 tile do ponto `npc`, com o desempate de `NpcInteraction.Nearest` | `AutoWalkArrival.NpcSearchTiles` | Tolera pequena diferença entre ponto e boneco sem pegar outro NPC |
| Área da coleta | `Around(coleta, 1)` | `QuestDestinations.GatherAreaRadius` | Para ao lado do item, dentro do alcance de pegar; não pega sozinho |
| Área de monstros e de `local` | `Around(ponto, raio)` do próprio ponto | `QuestDestinations` | Usa o raio de surgimento e o raio de chegada já definidos nos mapas |
| Escolha entre várias zonas | menor número de travessias; empate pelo id da zona e pela ordem das saídas | `ZoneRouteFinder` | Simples, previsível e recalculada a cada zona nova |
| Prazo de travamento | o maior entre 1.000 ms e 2 × a duração do último passo | `AutoWalker.MinStuckTimeoutMs`, `StuckStepFactor` | Cobre a lentidão de skill sem esperar demais quando o passo é recusado |
| Recálculos sem avanço antes de desistir | 3 | `AutoWalker.MaxRecalculations` | Evita ficar preso empurrando contra uma parede |
| Cor do destino (mundo e minimapa) | `#40e0a0`, contorno de 2 px no mundo e ponto de 3 px (ou quadrado vazado de 1 px na área) no minimapa | `AutoWalkMarker`, `Minimap` | Diferente do jogador, dos NPCs, do grupo e do `local` (`#40c0e0`) |
| Aviso de início | "Caminhando até {destino}." | `AutoWalkTexts.Walking` | Feedback de que a caminhada está ativa; o clique no chão não mostra aviso |
| Nome do destino no aviso | nome do NPC, do monstro ou do item em `data/`; no `ir_ate`, o nome da missão | `QuestDestinations` | Nomes já decididos; sem texto novo de mundo |
| Sem destino | "Não foi possível achar o objetivo no mapa." | `AutoWalkTexts.NoDestination` | Missão sem ponto conhecido |
| Sem caminho | "Não há caminho até lá." | `AutoWalkTexts.NoPath` | A* ou rota sem resultado, e clique em tile bloqueado |
| Travamento | "Caminhada interrompida." | `AutoWalkTexts.Interrupted` | Desistência depois dos recálculos |
| Chegada sem NPC à vista | "Você chegou ao destino." | `AutoWalkTexts.Arrived` | Feedback quando o diálogo não pode abrir |
| Cancelamento manual | sem aviso | `Main` | O próprio jogador cancelou |
