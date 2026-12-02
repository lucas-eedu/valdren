# Valores provisórios do combate (ataque básico)

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 3.3 (issue #53). O tipo do ataque de cada classe está em `data/classes.json` (`"provisorio": true`, campo `basicAttack`) e troca editando só `data/`. Os demais valores ficam no código, marcados como `PROVISÓRIO` (`DamageCalculator`, `ZoneOptions.CombatTimeoutMs`, `Zone`). As regras técnicas estão em `docs/tecnico/combate.md`.

O que já é **decidido** e não muda aqui:

- Combate por alvo selecionado, com o servidor validando alcance e linha de visão (`docs/design/2026-11-30-base-do-jogo.md`).
- Sem PvP na base.
- A Vila de Tharn é zona segura, sem combate (`docs/design/2026-12-01-regiao-campos-de-tharn.md`).
- Papéis das classes: DK e Arqueiro de dano físico, Mago de dano mágico.

## Valores

| Valor | Escolha | Onde fica | Motivo |
| --- | --- | --- | --- |
| Tipo do ataque básico | DK `fisico`, Arqueiro `fisico`, Mago `magico`, Healer `magico` | `data/classes.json` (`basicAttack`) | Segue os papéis **decididos**; o Healer usa cetro e tem ataque mágico (10) maior que o físico (6) nos valores provisórios da 3.2. |
| Fórmula do dano | `ataque do tipo − defesa do mesmo tipo do alvo` | `DamageCalculator` | Pedido na issue; simples de ler e de balancear. |
| Variação | ±10 %: `r` inteiro sorteado em [0, 20], dano = `(base × (90 + r) + 50) / 100` | `DamageCalculator` | Pedido na issue; só inteiros, 21 resultados com a mesma chance. |
| Arredondamento | para o inteiro mais próximo (meio para cima), pelo `+ 50` antes da divisão por 100 | `DamageCalculator` | Evita o viés para baixo do corte simples. |
| Mínimo | 1, aplicado **depois** da variação (base ≤ 0 dá 1) | `DamageCalculator` | Pedido na issue; ninguém fica imune ao ataque. |
| Tempo do estado em combate | 5 s depois do último ataque dado ou recebido | `ZoneOptions.CombatTimeoutMs` = 5000 | Pedido na issue; casa com a proposta da região ("alguns segundos" sem trocar de zona depois do combate). |
| Vida do alvo na mensagem | milésimos da vida máxima (0 a 1000), arredondados **para cima** enquanto houver vida | `EntityDamaged.TargetHpPermille` | Barra de vida precisa sem revelar a vida exata; alvo vivo nunca aparece com 0. |
| Primeiro ataque | imediato ao escolher o alvo (se as condições valem); reescolher não zera o ritmo | `Zone` | Resposta imediata ao clique, sem permitir acelerar o ataque trocando de alvo. |
| Atacar andando | permitido | `Zone` | Nada nos documentos proíbe; trocar depois é uma linha de código. |
| Zona segura nos rascunhos | só a Vila de Tharn | `data/zones/vila-de-tharn.tmj`, `tools/gerar-zonas-rascunho.cs` | **Decidido** no documento da região. |

## Dano entre as classes no nível 1

Atacante na linha, alvo na coluna; base, e entre parênteses a faixa com ±10 % (mínimo e máximo). Com os atributos de `docs/design/2026-12-02-valores-provisorios-atributos.md`. Serve só para ler a fórmula: na base não há PvP, e o dano em jogo é contra monstros, cujos números entram na tarefa 3.4. A tabela é conferida por teste (`DamageCalculatorTests.LevelOneTable_MatchesTheDesignDocument`).

| Atacante ↓ / alvo → | DK (def. f. 10, m. 6) | Arqueiro (6, 5) | Mago (4, 8) | Healer (6, 10) |
| --- | --- | --- | --- | --- |
| DK (físico 12) | 2 (2) | 6 (5–7) | 8 (7–9) | 6 (5–7) |
| Arqueiro (físico 14) | 4 (4) | 8 (7–9) | 10 (9–11) | 8 (7–9) |
| Mago (mágico 16) | 10 (9–11) | 11 (10–12) | 8 (7–9) | 6 (5–7) |
| Healer (mágico 10) | 4 (4) | 5 (5–6) | 2 (2) | 0 → 1 (1) |

Os extremos são `(base × 90 + 50) / 100` (r = 0) e `(base × 110 + 50) / 100` (r = 20), com mínimo 1.

## Pontos para revisar

- Se o Healer deve atacar com dano mágico ou físico.
- Se ±10 % é variação suficiente, ou se o jogo pede crítico (fica para outra tarefa).
- Se 5 s de estado em combate é o tempo certo para a regeneração reduzida e para o bloqueio das saídas.
- Se atacar andando continua permitido quando houver habilidades.
