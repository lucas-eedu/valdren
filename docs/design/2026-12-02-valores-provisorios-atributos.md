# Valores provisórios dos atributos das classes

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Os números estão em `data/classes.json` (`"provisorio": true`) e entraram com a tarefa 3.2 (issue #52). Trocar qualquer valor é só editar `data/`, sem mudar código.

O que já é **decidido** e não muda aqui:

- Atributos fixos por classe, crescendo com o nível, sem distribuição de pontos (estilo Lineage 2), em `docs/design/2026-11-30-base-do-jogo.md`.
- Os papéis das quatro classes (DK tanque e dano físico, Arqueiro dano físico à distância, Mago dano mágico em área, Healer cura e buffs), na mesma tabela.
- Todas as classes atacam à distância (decidido pelo Lucas em 2026-12-03, #229); o alcance do DK passou de 1 para 3 tiles (provisório, ver `docs/design/2026-12-04-valores-provisorios-combate-a-distancia.md`).
- O escopo da base: níveis 1 a 30.
- O jogo é data-driven (item 9 do plano técnico).

## Fórmula

Valor no nível N = valor no nível 1 + ganho por nível × (N − 1). Crescimento linear, todos os números inteiros.

A regeneração fica em **décimos de ponto por segundo** (`20` = 2,0 pontos por segundo), para o ganho por nível ser inteiro.

## Nível 1 e ganho por nível

| Atributo | DK | Arqueiro | Mago | Healer |
| --- | --- | --- | --- | --- |
| Vida máxima | 120 / 14 | 90 / 10 | 70 / 8 | 85 / 9 |
| Mana máxima | 30 / 3 | 40 / 4 | 80 / 10 | 70 / 9 |
| Ataque físico | 12 / 3 | 14 / 4 | 4 / 1 | 6 / 2 |
| Ataque mágico | 2 / 1 | 2 / 1 | 16 / 4 | 10 / 3 |
| Defesa física | 10 / 3 | 6 / 2 | 4 / 1 | 6 / 2 |
| Defesa mágica | 6 / 2 | 5 / 2 | 8 / 3 | 10 / 4 |
| Intervalo do ataque básico (ms) | 1500 / 0 | 1200 / 0 | 1600 / 0 | 1400 / 0 |
| Alcance do ataque básico (tiles) | 3 / 0 | 6 / 0 | 5 / 0 | 4 / 0 |
| Regeneração de vida (décimos/s) | 20 / 3 | 15 / 2 | 10 / 2 | 12 / 2 |
| Regeneração de mana (décimos/s) | 5 / 1 | 6 / 1 | 15 / 3 | 14 / 3 |

## Valores nos níveis 1, 5, 10, 20 e 30

Intervalo e alcance não mudam com o nível (DK 1500 ms e 3 tiles, Arqueiro 1200 ms e 6, Mago 1600 ms e 5, Healer 1400 ms e 4).

### DK

| Nível | Vida | Mana | At. físico | At. mágico | Def. física | Def. mágica | Reg. vida | Reg. mana |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 120 | 30 | 12 | 2 | 10 | 6 | 2,0/s | 0,5/s |
| 5 | 176 | 42 | 24 | 6 | 22 | 14 | 3,2/s | 0,9/s |
| 10 | 246 | 57 | 39 | 11 | 37 | 24 | 4,7/s | 1,4/s |
| 20 | 386 | 87 | 69 | 21 | 67 | 44 | 7,7/s | 2,4/s |
| 30 | 526 | 117 | 99 | 31 | 97 | 64 | 10,7/s | 3,4/s |

### Arqueiro

| Nível | Vida | Mana | At. físico | At. mágico | Def. física | Def. mágica | Reg. vida | Reg. mana |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 90 | 40 | 14 | 2 | 6 | 5 | 1,5/s | 0,6/s |
| 5 | 130 | 56 | 30 | 6 | 14 | 13 | 2,3/s | 1,0/s |
| 10 | 180 | 76 | 50 | 11 | 24 | 23 | 3,3/s | 1,5/s |
| 20 | 280 | 116 | 90 | 21 | 44 | 43 | 5,3/s | 2,5/s |
| 30 | 380 | 156 | 130 | 31 | 64 | 63 | 7,3/s | 3,5/s |

### Mago

| Nível | Vida | Mana | At. físico | At. mágico | Def. física | Def. mágica | Reg. vida | Reg. mana |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 70 | 80 | 4 | 16 | 4 | 8 | 1,0/s | 1,5/s |
| 5 | 102 | 120 | 8 | 32 | 8 | 20 | 1,8/s | 2,7/s |
| 10 | 142 | 170 | 13 | 52 | 13 | 35 | 2,8/s | 4,2/s |
| 20 | 222 | 270 | 23 | 92 | 23 | 65 | 4,8/s | 7,2/s |
| 30 | 302 | 370 | 33 | 132 | 33 | 95 | 6,8/s | 10,2/s |

### Healer

| Nível | Vida | Mana | At. físico | At. mágico | Def. física | Def. mágica | Reg. vida | Reg. mana |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | 85 | 70 | 6 | 10 | 6 | 10 | 1,2/s | 1,4/s |
| 5 | 121 | 106 | 14 | 22 | 14 | 26 | 2,0/s | 2,6/s |
| 10 | 166 | 151 | 24 | 37 | 24 | 46 | 3,0/s | 4,1/s |
| 20 | 256 | 241 | 44 | 67 | 44 | 86 | 5,0/s | 7,1/s |
| 30 | 346 | 331 | 64 | 97 | 64 | 126 | 7,0/s | 10,1/s |

## Regra da regeneração

- Um pulso a cada segundo (`GameStep.RegenInterval`, provisório), pelo relógio do ciclo do servidor.
- Fora de combate, cada pulso dá `regeneração / 10` pontos; em combate, **um quarto** disso (provisório).
- As frações se acumulam entre os pulsos (só com inteiros, em unidades de 1/40 de ponto), então 0,5/s vira 1 ponto a cada 2 segundos.
- Vida e mana nunca passam do máximo; ao encher, a fração acumulada zera.
- "Em combate" é o estado de combate do personagem na zona, que o combate (tarefas 3.3 e 3.4) vai ligar e desligar.

## Raciocínio

| Escolha | Motivo |
| --- | --- |
| DK com mais vida e defesa física | Papel **decidido** de tanque e dano físico; ataque físico só abaixo do Arqueiro para o tanque também causar dano. |
| Arqueiro com maior ataque físico e alcance 6 | Papel **decidido** de dano físico à distância; vida e defesas medianas como contrapartida. |
| Mago com maior ataque mágico e mana, menor vida e defesa física | Papel **decidido** de dano mágico em área; o "canhão de vidro" clássico. |
| Healer com maior defesa mágica e mana logo abaixo do Mago | Papel **decidido** de cura e buffs; escudo na mão justifica defesas acima do Mago. |
| Crescimento linear | Simples de ler e revisar; uma curva entra trocando só os números de `data/`. |
| Intervalo e alcance sem ganho por nível | O ritmo e o alcance vêm da arma e das skills; o campo existe para poder mudar sem código. |
| Alcances 3 / 6 / 5 / 4 tiles | DK com golpe que viaja, o mais curto das quatro (era 1, corpo a corpo, até a #229); arco mais longo, cajado e cetro intermediários, numa zona de 160×160 tiles. |
| Intervalos 1200–1600 ms | Ataque básico automático perceptível a 20 passos por segundo; o Arqueiro ataca mais vezes, o Mago mais devagar. |
| Regeneração ≈ 1,5–3 % do máximo por segundo | Encher fora de combate em 35–60 s, sem tornar o descanso instantâneo. |
| Em combate, um quarto da regeneração | Fixado na issue como provisório. |
| Pulso de regeneração a cada 1 s | Valor "por segundo" literal; no máximo uma mensagem de estado por segundo por causa da regeneração. |
| Mínimos de validação (intervalo ≥ 100 ms; vida, mana e alcance ≥ 1) | Barram dados absurdos sem limitar o balanceamento. |

A ordem dos papéis (DK com mais vida e defesa física; Arqueiro com maior ataque físico e alcance; Mago com maior ataque mágico e mana; Healer com maior defesa mágica e a segunda maior mana) vale nos níveis 1 e 30 e é conferida por teste (`tests/Valdren.Tests/GameDataContentTests.cs`).

## Para revisar

- Os números de cada classe, depois de testar o combate (3.3) e os monstros (3.4).
- Curva linear ou crescente por nível.
- O fator de um quarto da regeneração em combate e o pulso de 1 s.
