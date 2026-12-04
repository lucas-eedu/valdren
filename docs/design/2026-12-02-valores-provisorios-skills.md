# Valores provisórios do sistema de skills

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 4.1 (issue #57); a tarefa 4.2 (issue #58) acrescentou as 12 skills dos níveis 1, 5 e 10 (seções no fim), com nomes, descrições e números também provisórios. Os números de cada skill ficam em `data/skills.json` (`"provisorio": true`) e trocam editando só `data/`; as fórmulas e os limites ficam no código, marcados como `PROVISÓRIO` (`SkillFormulas`, `StatModifier`, `GameDataLoader.MinModifierPercent` e `GameDataLoader.MinEffectDurationMs`). As regras técnicas estão em `docs/tecnico/skills.md` e o formato em `docs/tecnico/formato-de-dados.md`.

O que já é **decidido** e não muda aqui (`docs/design/2026-11-30-base-do-jogo.md`):

- 5 skills por classe, liberadas nos níveis 1, 5, 10, 15 e 20.
- A área é lançada num ponto do chão.
- O servidor valida alcance, recarga, custo de mana e linha de visão.
- Sem PvP na base; a Vila de Tharn é zona segura.
- Números de conteúdo em `data/`, regras em código (item 9 do plano técnico).

## Valores

| Valor | Escolha | Motivo |
| --- | --- | --- |
| Conteúdo de `data/skills.json` | as 12 skills da tarefa 4.2 (ver "Skills dos níveis 1, 5 e 10"), mais as 2 skills de monstro da 8.3 (ver "Skills de monstro") | Uma skill por classe nos níveis 1, 5 e 10; os níveis 15 e 20 ficam para depois do primeiro entregável. As skills de teste continuam só em `tests/`. |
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
| Quem conhece a skill | só as aprendidas com o mestre da classe (tarefa 4.3); para usar, a skill precisa estar aprendida e liberada (da classe e com `requiredLevel` até o nível). Desde a #230, a skill inicial da classe já vem aprendida na criação | Pedido da 4.3: o mestre ensina as skills dos níveis 1, 5 e 10; valores do aprendizado em `docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md`. |
| Ordem de validação | a lista de `docs/tecnico/skills.md` | Checagens que não dependem do alvo primeiro. |
| Textos das skills de teste | nomes e descrições de teste ("Golpe de teste") só em `tests/` | Nunca aparecem no jogo. |

## Skills dos níveis 1, 5 e 10

Tarefa 4.2 (issue #58). Status: **proposta provisória, a revisar pelo Lucas** (nomes, descrições e números). Seguem os papéis **decididos** das classes (`docs/design/2026-11-30-base-do-jogo.md`): DK tanque e dano físico (todas as classes atacam à distância desde a #229), Arqueiro dano físico à distância, Mago dano mágico em área, Healer cura e buffs. Recarga em milissegundos; alcance e raio em tiles; "porcentagem" dos efeitos é sobre o atributo base.

| id | Nome | Classe | Nível | Alvo | Alcance | Raio | Mana | Recarga (ms) | Efeitos | Descrição |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `talho-firme` | Talho Firme | DK | 1 | inimigo | 3 | 0 | 3 | 2000 | dano físico: power 8, attackPercent 120 | Um corte de espada tão firme que o fio corre pelo ar até o inimigo. |
| `postura-de-muralha` | Postura de Muralha | DK | 5 | próprio | 0 | 0 | 12 | 20000 | buff de defesa física +50 % por 10 s | Fecha a guarda atrás do escudo e aumenta a própria defesa física. |
| `pancada-de-escudo` | Pancada de Escudo | DK | 10 | inimigo | 3 | 0 | 10 | 8000 | dano físico: power 10, attackPercent 100; lentidão (passo +50 %) por 4 s | Bate o escudo e lança uma onda de impacto que fere o inimigo e o deixa mais lento. |
| `flecha-certeira` | Flecha Certeira | Arqueiro | 1 | inimigo | 6 | 0 | 3 | 2000 | dano físico: power 6, attackPercent 130 | Um disparo mirado com calma, mais forte que o tiro comum. |
| `disparo-rasteiro` | Disparo Rasteiro | Arqueiro | 5 | inimigo | 6 | 0 | 10 | 10000 | dano físico: power 4, attackPercent 80; lentidão (passo +60 %) por 5 s | Uma flecha nas pernas que fere e deixa o inimigo mais lento. |
| `flecha-rompe-guarda` | Flecha Rompe-guarda | Arqueiro | 10 | inimigo | 6 | 0 | 14 | 12000 | dano físico: power 10, attackPercent 110; defesa física −30 % por 6 s | Acerta a junta da armadura e enfraquece a defesa física do alvo. |
| `seta-de-brasa` | Seta de Brasa | Mago | 1 | inimigo | 5 | 0 | 4 | 2000 | dano mágico: power 8, attackPercent 120 | Lança uma seta de fogo num inimigo. |
| `circulo-de-brasas` | Círculo de Brasas | Mago | 5 | área no chão | 5 | 1 (3×3) | 20 | 8000 | dano mágico: power 6, attackPercent 90 | Acende o chão num ponto e queima quem estiver em volta. |
| `geada-rasteira` | Geada Rasteira | Mago | 10 | área no chão | 5 | 2 (5×5) | 30 | 14000 | dano mágico: power 8, attackPercent 70; lentidão (passo +50 %) por 4 s | Cobre o chão de gelo, fere e deixa lentos os inimigos da área. |
| `toque-de-alivio` | Toque de Alívio | Healer | 1 | aliado | 5 | 0 | 10 | 3000 | cura: power 15, attackPercent 150 | Fecha feridas de um aliado ou de si mesmo. |
| `lampejo-do-cetro` | Lampejo do Cetro | Healer | 1 | inimigo | 5 | 0 | 3 | 2000 | dano mágico: power 6, attackPercent 110 | Uma descarga de luz pelo cetro que fere um inimigo. |
| `guarda-partilhada` | Guarda Partilhada | Healer | 10 | aliado | 5 | 0 | 15 | 15000 | buff de defesa física +30 % e de defesa mágica +30 % por 30 s | Estende a proteção a um aliado e aumenta as defesas dele. |

Desde a #230 (2026-12-04), a tabela traz o custo e a recarga menores das quatro skills iniciais (`talho-firme`, `flecha-certeira`, `seta-de-brasa` e `lampejo-do-cetro`) e o `lampejo-do-cetro` no nível 1, em vez do 5. Os motivos e os valores anteriores estão em `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`.

Motivos:

- **Dano de abertura no nível 1 para todas as classes**: todos jogam sozinhos desde o começo. DK, Arqueiro e Mago abrem com a skill de dano do nível 1. O Healer abre também com a cura, que é o papel **decidido** da classe; desde a #230 o Lampejo do Cetro desce para o nível 1 e é a skill inicial dele (decidido por delegação, a revisar).
- **DK**: o nível 5 dá a defesa (papel de tanque) e o 10 a lentidão; alcance 3, igual ao ataque básico (era 1, corpo a corpo, até a #229: o golpe agora viaja até o alvo); recarga longa no buff (20 s para 10 s de efeito) para ele não ficar sempre ativo.
- **Arqueiro**: alcance 6, igual ao ataque básico; controle no 5 (lentidão) e enfraquecimento no 10 (defesa física −30 %); o maior dano em alvo único a partir do nível 10, coerente com "dano físico à distância" (nos níveis 1 e 5 o Mago fica um pouco à frente; ver Pontos para revisar).
- **Mago**: duas áreas no chão (5 e 10), porque o papel é "dano mágico em área"; raio 1 (3×3) e depois 2 (5×5); mana alta, coerente com a maior mana das classes.
- **Healer**: cura e dano no 1 (o dano estava no 5 até a #230) e buff no 10; o nível 5 fica sem skill nova até existirem as dos níveis 15 e 20. O dano vem antes do buff para a classe ser jogável sozinha; o buff vale no próprio (alvo `aliado` aceita o próprio). Cura com `attackPercent` 150 para crescer com o ataque mágico. Nomes sem termos religiosos, porque o mundo decidido não define fé nem deuses.
- **Lentidão** em porcentagem sobre o passo: um saqueador de passo 300 ms vai a 450 ms (+50 %) ou 480 ms (+60 %); durações de 4 a 5 s para não travar o monstro a luta inteira.
- **Nomes**: descritivos, em português, sem nomes próprios do mundo e sem nomes dos jogos de referência; evitados de propósito nomes genéricos do gênero, como "Chuva de Flechas" e "Bola de Fogo".

## Comparação entre as classes nos níveis 1, 5 e 10

**Nota (#230):** as tabelas desta seção são anteriores à #230 e usam o custo e a recarga antigos das skills iniciais e o Lampejo do Cetro no nível 5. A conta com os valores novos no nível 1 está em `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`.

Método (aproximação): atributos de `data/classes.json` no nível (base + ganho por nível × (nível − 1)), sem defesa do alvo e sem a variação de ±10 %.

- **Dano por segundo** = ataque básico (ataque do tipo ÷ intervalo) + a soma de (dano da skill ÷ recarga) das skills de dano conhecidas no nível, com dano da skill = `power + ataque do tipo × attackPercent / 100`. Nas áreas do Mago, o valor com 1 alvo e com 3 alvos (só a parte da área multiplica).
- **Mana por luta** = mana gasta numa luta de 10 s usando cada skill sempre que a recarga vence (a primeira no instante 0; o buff uma vez), comparada à mana máxima mais a regeneração em combate em 10 s (um quarto da regeneração normal).

Ataque do tipo da classe (físico para DK e Arqueiro, mágico para Mago e Healer):

| Classe | Nível 1 | Nível 5 | Nível 10 | Intervalo do básico |
| --- | --- | --- | --- | --- |
| DK | 12 | 24 | 39 | 1,5 s |
| Arqueiro | 14 | 30 | 50 | 1,2 s |
| Mago | 16 | 32 | 52 | 1,6 s |
| Healer | 10 | 22 | 37 | 1,4 s |

### Dano por segundo

| Classe | Nível 1 | Nível 5 | Nível 10 |
| --- | --- | --- | --- |
| DK | 13,6 (básico 8,0 + Talho 5,6) | 25,2 (16,0 + 9,2) | 45,8 (26,0 + Talho 13,7 + Pancada 6,1) |
| Arqueiro | 17,7 (11,7 + Flecha 6,1) | 39,1 (25,0 + 11,3 + Disparo 2,8) | 69,2 (41,7 + 17,8 + 4,4 + Rompe-guarda 5,4) |
| Mago, 1 alvo | 19,1 (10,0 + Seta 9,1) | 39,8 (20,0 + 15,5 + Círculo 4,4) | 65,7 (32,5 + 23,5 + 6,6 + Geada 3,2) |
| Mago, 3 alvos | 19,1 | 48,5 | 85,3 |
| Healer | 7,1 (só o básico) | 23,3 (15,7 + Lampejo 7,6) | 38,1 (26,4 + 11,7) |

A cura do Healer (`toque-de-alivio`) dá 30 pontos no nível 1, 48 no 5 e 70 no 10, cerca de 10, 16 e 23 de vida por segundo se usada sempre que a recarga vence.

### Mana por luta de 10 s

| Classe | Gasto nv 1 / 5 / 10 | Mana máxima nv 1 / 5 / 10 | Regeneração em combate em 10 s (nv 1 / 5 / 10) |
| --- | --- | --- | --- |
| DK | 18 / 30 / 50 | 30 / 42 / 57 | 1,3 / 2,3 / 3,5 |
| Arqueiro | 18 / 28 / 42 | 40 / 56 / 76 | 1,5 / 2,5 / 3,8 |
| Mago | 32 / 72 / 102 | 80 / 120 / 170 | 3,8 / 6,8 / 10,5 |
| Healer | 0 em dano (cura: 10 por uso) / 24 / 39 (24 de dano + 15 do buff) | 70 / 106 / 151 | 3,5 / 6,5 / 10,3 |

## Skills de monstro (tarefa 8.3)

Desde a tarefa 8.3 (issue #78), `data/skills.json` tem também, no fim do arquivo, 2 **skills de monstro**, sem `classId`: `marca-da-fraqueza` (Marca da fraqueza, debuff de −20 % nos ataques físico e mágico por 8 s, recarga 16 s, alcance 4) e `lanca-de-cinza` (Lança de cinza, dano mágico com `power` 6 e `attackPercent` 120, recarga 8 s, alcance 4), as duas do Acólito do culto. Skill de monstro só tem o alvo `inimigo`, não custa mana e nunca é liberada nem ensinada a jogador; a IA a usa pelas mesmas regras de alcance, linha de visão e recarga desta tarefa. Os números, os textos e as regras de uso (a skill ocupa a vez do ataque básico) são provisórios e estão em `docs/design/2026-12-02-valores-provisorios-monstros.md`.

## Pontos para revisar

- O DK no nível 10 gasta quase toda a mana numa luta de 10 s (50 de 57): ou a luta é curta, ou ele escolhe entre a defesa e o dano.
- Em alvo único, o Mago fica um pouco à frente nos níveis 1 e 5 (19,1 contra 17,7; 39,8 contra 39,1) e o Arqueiro passa à frente no 10 (69,2 contra 65,7); com 3 ou mais alvos na área, o Mago passa à frente com folga. Vale decidir se o Arqueiro deve liderar o alvo único desde cedo.
- O Healer tem o menor dano, de propósito (papel de cura e buffs); vale conferir se o nível 1 a 4, só com o básico, não fica lento demais sozinho.
- Os níveis de melhoria das skills até o 30 (proposta do design) e as skills dos níveis 15 e 20 não entram nesta tarefa.
