# Valores provisórios do quadro de avisos

Data: 2026-12-02

> **Substituído em parte pela #222 (cadeia única).** O quadro continua no mapa e em `data/npcs.json`, mas desativado: não dá nenhuma missão e o texto dele manda o jogador à Capitã. A repetível de exemplo (`javalis-nas-cercas`) saiu dos dados. O que vale agora está em `docs/design/2026-12-03-valores-provisorios-cadeia-principal.md`.

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 6.5 (issue #68). O quadro fica em `data/npcs.json`, o nó dele em `data/dialogs.json` e a missão de exemplo em `data/quests.json` (os três com `"provisorio": true`); trocam editando só `data/`. A posição do quadro na Vila vem do `tools/gerar-zonas-rascunho.cs` (marcada como PROVISÓRIA) e vai para `data/zones/vila-de-tharn.tmj` pelo script. As regras técnicas estão em `docs/tecnico/missoes.md` (seção "Quadro de avisos (6.5)") e o formato em `docs/tecnico/formato-de-dados.md`.

O que já é **decidido** e não muda aqui (`docs/design/2026-12-01-regiao-campos-de-tharn.md`): a Vila de Tharn tem um quadro de avisos com missões secundárias repetíveis (caçar, coletar), opcionais; os Pastos do Moinho e o javali do campo; o ato 1 "Chegada".

## Valores

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Regra de repetição | Repetível pode ser aceita de novo assim que entregue, sem limite diário nem semanal, quantas vezes quiser | Fixada na issue como provisória; limite e reinício por horário estão fora do escopo. Já é o comportamento da 6.2. |
| Persistência da repetição | A vez atual em `CharacterQuests` (progresso zerado no novo aceite); as anteriores só como uma linha em `CharacterCompletedQuests`, sem contador de vezes | Não cresce com as repetições e não pede migração. |
| Id e nome do NPC | `quadro-de-avisos-tharn`, "Quadro de avisos" | "Sem nome de pessoa" (issue); o sufixo da vila deixa espaço para quadros de Posto Ardun e Forte Kessra. |
| Tipo do NPC | `kind: "quadro"` em `data/npcs.json` (`NpcKind.NoticeBoard`); ausente é `pessoa` | "Tipo próprio" pedido na issue sem mexer no protocolo; a arte do quadro (8.x) pode usar o tipo depois. |
| Só repetíveis no quadro | Missão dada por NPC `quadro` precisa ser `repetivel` (recusa na carga) | O documento da região põe só repetíveis no quadro; afrouxar é tirar a validação. |
| Posição | Tile (76, 76) da Vila, no terreiro de terra, a 4 tiles da entrada (80, 80) e do renascimento (72, 72) e a 8 da Capitã | Perto de quem chega, sem encostar em outro NPC; a disposição final é da 8.1. Posição substituída na 8.1e; ver `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md`. |
| Nó do diálogo | `quadro-tharn-avisos`, texto: "Folhas pregadas na madeira, umas sobre as outras, algumas já desbotadas pela chuva. A guarda da paliçada paga a quem faz o serviço." | Tom sério; o quadro "fala" como descrição, já que não é pessoa. |
| Escolhas do quadro | "Aviso: javalis nas cercas." (`aceitar_missao`), "Entregar: javalis nas cercas." (`entregar_missao`), "Afastar-se." (`fechar`) | As duas de missão só aparecem quando cabem; "Afastar-se." é a escolha sem condição exigida. |
| Missão de exemplo | `javalis-nas-cercas`, "Javalis nas Cercas", `repetivel`, dada e recebida pelo quadro, nível mínimo 2, sem pré-requisito | Caça, como pede o documento da região; o javali do campo é dos Pastos do Moinho (níveis 2–4), diferente do coelho da missão principal. |
| Objetivo | Derrotar 6 `javali-do-campo` | Um pouco mais que a missão principal (5 coelhos), com monstro mais forte. |
| Recompensa | 90 de experiência, nenhum item | Abaixo dos 120 da primeira principal e bem abaixo da média de ~450 da região (`docs/design/2026-12-02-valores-provisorios-progressao.md`): a repetível é "para quem quer subir um pouco mais" e não deve render mais que a história; somada aos 6 abates (cerca de 23 cada no nível 2) dá perto de 230. |
| Texto de oferta | "Aviso da guarda: javalis do campo reviram as cercas dos Pastos do Moinho e espantam quem trabalha a terra. Abata seis e volte a este quadro. Paga-se sempre que o serviço for feito." | Dentro do ato 1 (a vila precisa de comida) e explica que é repetível. |
| Texto de andamento | "O aviso continua pregado: seis javalis nos Pastos do Moinho." | Curto, lembra o objetivo. |
| Texto de conclusão | "A guarda risca seu nome ao pé do aviso e deixa o pagamento. O aviso continua pregado: os javalis sempre voltam." | Fecha a vez e sugere a repetição. |

Nenhum desses valores contradiz o decidido (Vila de Tharn, quadro com repetíveis de caça e coleta, Pastos do Moinho e o javali do campo são do documento da região).

## Fora desta tarefa

- Limite diário ou semanal das repetíveis e reinício por horário.
- Contador de quantas vezes cada repetível foi entregue.
- Arte própria do quadro (hoje é desenhado como qualquer NPC) e a disposição final da Vila (8.1).
