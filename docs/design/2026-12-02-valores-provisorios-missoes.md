# Valores provisórios das missões

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 6.2 (issue #65). A missão de exemplo fica em `data/quests.json` e as escolhas e falas da Capitã em `data/dialogs.json` (os dois com `"provisorio": true`); trocam editando só `data/`. O limite de missões ativas fica no código, em `QuestRules.MaxActive`, marcado como `PROVISÓRIO`; o alcance de coleta reaproveita o `ZoneOptions.NpcInteractRangeTiles`, também provisório. As regras técnicas estão em `docs/tecnico/missoes.md` e o formato em `docs/tecnico/formato-de-dados.md` e `docs/tecnico/formato-de-zona.md`.

O que já é **decidido** e não muda aqui (`docs/design/2026-12-01-regiao-campos-de-tharn.md`): os cinco tipos de objetivo (falar, derrotar, coletar, ir até, chefe), a Capitã Mareth Ivenn, os Pastos do Moinho (níveis 1–3) com o coelho-de-chifre e o ato 1 "Chegada". Também **decididos** no plano técnico: banco fora do ciclo (item 7) e jogo data-driven (item 9).

## Regras

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Limite de missões ativas | 20 (`QuestRules.MaxActive`) | Fixado na issue como provisório. |
| Aceitar e entregar fecham o diálogo | Sim, como o `ensinar-skill` aceito | Mesma convenção da 4.3; a apresentação dos três textos fica para a janela da 6.4, que lê `data/quests.json`. |
| Ids das ações | `aceitar_missao` e `entregar_missao`, com sublinhado | Como escritos na issue, embora o id existente `ensinar-skill` use hífen; trocar é editar `DialogActionIds` e `data/dialogs.json`. |
| Alcance para pegar item de coleta | O mesmo do NPC, `ZoneOptions.NpcInteractRangeTiles` (3) | A issue pede "interagir de perto, como com um NPC". |
| Unidade do `reaparecimento` da coleta | Segundos | Mais fácil de editar no Tiled que milissegundos. |
| Quantidade por queda e por coleta | 1 unidade | O mais simples; a chance controla o ritmo. |
| Queda com inventário cheio | ~~A unidade se perde, sem mensagem~~ Substituído na #231: cai no chão como item do dono, com aviso no chat | Ver `docs/design/2026-12-04-valores-provisorios-auto-loot.md`. |
| Coleta com inventário cheio | Recusa com `GatherRejected(InventoryFull)`, o ponto não some | Não desperdiça o ponto de todos. |
| Entregar tira os itens de coleta | Tira `count` de cada item de `coletar` | Padrão do gênero; o item de missão não serve para mais nada. |
| Abandonar tira os itens de coleta | Tira **todas** as unidades dos itens de `coletar` da missão | O item de missão só existe por causa dela. |
| Um item de coleta por missão | O mesmo `itemId` não pode ser coletado em duas missões | Torna abandonar e entregar inequívocos; afrouxar depois é tirar a validação. |
| Crédito de `derrotar`, `chefe` e da queda | Quem recebe a experiência do abate (regra atual de `docs/tecnico/progressao.md`) e, em grupo, cada membro elegível com a missão ativa, cada um com o próprio sorteio de queda (7.2). Exceção (8.7): o `chefe` de um chefe vai também para todo jogador da tabela de dano dele ainda na zona (vivo ou morto), uma vez cada; a queda não muda | Valores do grupo em `docs/design/2026-12-02-valores-provisorios-grupo.md`; regras em `docs/tecnico/grupo.md` e `docs/tecnico/chefes.md`; a exceção está em `docs/design/2026-12-02-valores-provisorios-chefes.md`. |
| Salvamento imediato | Aceitar, entregar e abandonar salvam; avanço de objetivo vai nos gatilhos de sempre | Igual ao tratamento da subida de nível. |
| `QuestIdMaxLength` (coluna do banco) | 64 | Igual aos outros ids gravados (`ItemIdMaxLength`, `SkillIdMaxLength`). |

## A missão de exemplo

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Missão | `coelhos-dos-pastos`, "Carne para a Paliçada", `principal`, nível mínimo 1, sem pré-requisito, a Capitã dá e recebe, derrotar 5 `coelho-de-chifre` | Pedida na issue; encaixa no ato 1 "Chegada" (a vila precisa de comida) e nos Pastos do Moinho (níveis 1–3), onde o coelho é o monstro do nível 1. A missão principal final do ato é da 8.4. |
| Texto de oferta | "A vila come o que a paliçada protege, e hoje ela protege pouco. Os coelhos-de-chifre engordam nos Pastos do Moinho, logo depois do portão sul. Traga a carne de cinco deles; o cozinheiro do posto faz o resto." | Tom sério do mundo; liga à falta de comida do ato 1. |
| Texto de andamento | "Cinco coelhos, Desbravador. Nos pastos, depois do portão sul. A fome não espera." | Curto, lembra o objetivo. |
| Texto de conclusão | "Carne de verdade, enfim. Hoje ninguém dorme com fome em Tharn. Guarde a força: os pastos não têm só coelhos." | Fecha a missão e aponta para os saqueadores do ato 1. |
| Escolhas da Capitã | "Há trabalho nos pastos?" (`aceitar_missao`) e "Os coelhos foram abatidos." (`entregar_missao`), no nó `mareth-boas-vindas`, antes de "Até logo." | O nó inicial é onde o jogador sempre passa; as escolhas só aparecem quando cabem. |
| Texto novo de `mareth-pronto` | "Servir é fazer o que é pedido, quando é pedido. Quando eu tiver trabalho para você, vai saber." | O texto anterior ("Ainda não...") contradizia a missão disponível. |

Nenhum desses valores contradiz o decidido. As zonas de rascunho não ganham ponto `local` nem `coleta` nesta tarefa; os testes usam mapas e missões próprios (`tests/Valdren.Tests/GameData/missoes-de-teste/` e `tests/Valdren.Tests/Zones/pontos-de-missao.tmj`).

## Recompensas (6.3)

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 6.3 (issue #66). A recompensa fica no campo `rewards` de `data/quests.json` (arquivo com `"provisorio": true`); trocar é editar só `data/`. Já **decidido** e aplicado aqui: experiência principalmente de missões (`docs/design/2026-11-30-base-do-jogo.md`) e sets e armas como recompensa de missão (seção 5 de `docs/design/2026-12-01-regiao-campos-de-tharn.md`). Regras técnicas em `docs/tecnico/missoes.md`.

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Experiência de `coelhos-dos-pastos` | 120 | Somada aos 5 coelhos da missão (5 × 6 = 30), dá exatamente os 150 do nível 1 para o 2: a primeira missão leva ao nível 2. A média da região é cerca de 450 por missão (`2026-12-02-valores-provisorios-progressao.md`), e a primeira missão do ato 1 fica abaixo da média. |
| Itens de `coelhos-dos-pastos` | Nenhum | Não há consumível em `data/items.json`; o set e a arma iniciais já vêm equipados na criação e o set do nível 5 é da missão do fim do ato 1 (**decidido** na região), que ainda não existe. |
| `rewards` em `quests.json` | Opcional; `experience` padrão 0; `items` opcional e não vazio | Missão sem recompensa continua válida; trocar é editar `data/`. |
| Item de recompensa do tipo `missao` | Permitido (**decidido** pelo dono em 2026-12-02, #131) | Era recusado na carga na 6.3. Passou a ser aceito para a carta de Brask chegar de fato ao Tobias no ato 2. |
| Recompensa de equipamento | Vai para o inventário, não é equipada sozinha | "Equipamento é item" (issue); o jogador equipa pela tela da 5.x. |
| Redução por nível na experiência de missão | Nenhuma | A redução da 3.5 é para abate de monstro abaixo do nível; a missão já tem nível mínimo. |
| Inventário cheio na entrega | Recusa com `InventoryFull`, a escolha de entregar continua visível | Tudo ou nada (issue); o jogador vê o motivo, como o `TooManyActive` no aceitar. |
| Experiência no nível 30 | Ignorada, `QuestRewarded` com 0; itens entregues | Mesmo teto da 3.5. |
| Aviso de experiência de missão | Só `QuestRewarded`, sem `ExperienceGained` | O `ExperienceGained` identifica o monstro de origem; o cliente atual não mostra nada nele. |

Fica para depois (não bloqueia a 6.3): quando os sets dos níveis 5 e 10 entrarem como recompensa (8.x), decidir se a recompensa varia por classe (cada classe recebe o seu set) ou se o jogador escolhe. A escolha entre recompensas e a moeda estão fora do escopo da 6.3. Nenhum desses valores contradiz o decidido.
