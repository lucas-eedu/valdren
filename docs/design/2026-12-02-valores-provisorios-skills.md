# Valores provisórios do sistema de skills

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 4.1 (issue #57). Os números de cada skill ficam em `data/skills.json` (`"provisorio": true`) e trocam editando só `data/`; as fórmulas e os limites ficam no código, marcados como `PROVISÓRIO` (`SkillFormulas`, `StatModifier`, `GameDataLoader.MinModifierPercent` e `GameDataLoader.MinEffectDurationMs`). As regras técnicas estão em `docs/tecnico/skills.md` e o formato em `docs/tecnico/formato-de-dados.md`.

O que já é **decidido** e não muda aqui (`docs/design/2026-11-30-base-do-jogo.md`):

- 5 skills por classe, liberadas nos níveis 1, 5, 10, 15 e 20.
- A área é lançada num ponto do chão.
- O servidor valida alcance, recarga, custo de mana e linha de visão.
- Sem PvP na base; a Vila de Tharn é zona segura.
- Números de conteúdo em `data/`, regras em código (item 9 do plano técnico).

## Valores

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Conteúdo de `data/skills.json` | lista vazia | Nesta tarefa só entram skills de teste (em `tests/`); as 12 reais são da 4.2. Evita criar nomes e textos de jogo antes da hora. |
| Fórmula do dano de skill | `power + ataque do tipo × attackPercent / 100 − defesa do mesmo tipo`, depois ±10 % e mínimo 1 | "Valor base mais uma fração do ataque", com a mesma defesa, variação e mínimo do ataque básico (`docs/design/2026-12-02-valores-provisorios-combate.md`). |
| Fórmula da cura | `power + ataque mágico × attackPercent / 100`, sem variação, até a vida máxima | Mesmo formato do dano; o Healer é de ataque mágico nos valores provisórios; sem variação para a cura ser previsível. |
| Porcentagem dos modificadores | sobre o atributo **base** (classe e nível, ou monstro no nível), truncada em direção a zero | Dois efeitos em porcentagem não se multiplicam; só inteiros, como o resto do cálculo. |
| Pisos depois dos efeitos | os mesmos de `StatCalculator` (vida, mana, intervalo e alcance ≥ 1, o resto ≥ 0); passo ≥ 50 ms | Reaproveita a regra da 3.2; 50 ms é o mínimo de `stepDurationMs` em `data/monsters.json`. |
| Limites do formato | porcentagem ≥ −100; `durationMs` ≥ 100; `value` ≠ 0 | Evita atributo negativo por porcentagem, efeito mais curto que um passo do ciclo e efeito sem efeito. |
| Diagonal com lentidão | `round(passo efetivo × fator da diagonal da zona)` | A mesma regra que os monstros já usam. |
| Renovação | mesmo efeito = mesma skill e mesma posição na lista; renova a duração, não acumula; efeitos diferentes se somam | Pedido na issue; a identidade pela skill é a mais simples de explicar. |
| Recargas | não zeram na morte; vão junto na troca de zona | Evita usar a morte ou a saída para zerar recarga. |
| Efeitos na troca de zona | vão junto, com o tempo restante | O buff não some ao atravessar a saída. |
| Efeitos e recargas no banco | não são gravados (somem ao desconectar) | Sem migração nesta tarefa; as durações são curtas. |
| Monstro voltando ao ponto | não pode ser alvo de skill (`InvalidTarget`) e perde os efeitos ao chegar ao ponto | Coerente com a regra atual: voltando, ignora ataques; ao chegar, vida cheia e tabela zerada. |
| Área sem ninguém | o uso vale (gasta mana, inicia a recarga, põe em combate) | A área é lançada num ponto do chão, não num alvo. |
| Em combate | só skill ofensiva e cura em jogador em combate mudam o estado; buff não | A regra da issue. |
| Quem conhece a skill | todas as da classe com `requiredLevel` até o nível | Regra provisória até a 4.3 (mestre de skills). |
| Ordem de validação | a lista de `docs/tecnico/skills.md` | Checagens que não dependem do alvo primeiro. |
| Textos das skills de teste | nomes e descrições de teste ("Golpe de teste") só em `tests/` | Nunca aparecem no jogo. |
