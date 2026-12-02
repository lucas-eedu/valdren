# Valores provisórios da progressão (experiência, nível, morte e renascimento)

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 3.5 (issue #55). A curva fica em `data/levels.json` (`"provisorio": true`) e troca editando só `data/`; a experiência de cada monstro continua em `data/monsters.json`; a tabela de redução por nível fica no código, marcada como `PROVISÓRIO` (`ExperienceRules.ReductionPercents` em `src/Valdren.Shared/Progression/ExperienceRules.cs`). As regras técnicas estão em `docs/tecnico/progressao.md`.

O que já é **decidido** e não muda aqui (`docs/design/2026-11-30-base-do-jogo.md`):

- Níveis de 1 a 30 na base.
- A experiência vem principalmente de missões e um pouco dos monstros.
- Morrer perde uma parte da experiência do nível atual, sem perder itens, e o personagem renasce na cidade da região.
- Números de conteúdo em `data/`, regras em código (item 9 do plano técnico).

## Curva de experiência (`data/levels.json`)

`experienceToNext` é a experiência para ir do nível N ao N+1. Fórmula: `50 × N² + 100 × N` do 1 ao 29; o nível 30 tem 0 (teto: a experiência para de subir e fica 0).

| N | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Para o próximo | 150 | 400 | 750 | 1200 | 1750 | 2400 | 3150 | 4000 | 4950 | 6000 |

| N | 11 | 12 | 13 | 14 | 15 | 16 | 17 | 18 | 19 | 20 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Para o próximo | 7150 | 8400 | 9750 | 11200 | 12750 | 14400 | 16150 | 18000 | 19950 | 22000 |

| N | 21 | 22 | 23 | 24 | 25 | 26 | 27 | 28 | 29 | 30 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Para o próximo | 24150 | 26400 | 28750 | 31200 | 33750 | 36400 | 39150 | 42000 | 44950 | 0 |

**Raciocínio:** crescimento quadrático simples de ler. Para chegar do nível 1 ao 10 são 18 750 de experiência. Na premissa da issue (cerca de **70 % de missões e 30 % de monstros** na região 1–10), os monstros dão cerca de 5 625 e as 29 missões da região (12 principais, 12 secundárias e 5 repetíveis, quantidade **decidida**) cerca de 13 125, ou seja, em média cerca de 450 por missão; a divisão por missão é da tarefa 6.3. Os níveis 10 a 30 seguem a mesma fórmula só para a curva existir inteira; serão revistos com as regiões 2 e 3.

## Experiência por monstro (`data/monsters.json`)

Mantidos os valores da 3.4 (`docs/design/2026-12-02-valores-provisorios-monstros.md`): Coelho-de-chifre 6 (+2 por nível), Javali do campo 15 (+4), Saqueador 20 (+5). Já são proporcionais ao tempo de luta e coerentes com a curva acima; nada muda em `data/monsters.json`.

Quem recebe é o jogador que causou mais dano ao monstro (ainda na zona e vivo); empate, quem golpeou primeiro. Experiência dividida em grupo é da tarefa 7.2.

## Redução contra monstro abaixo do nível

Constante `PROVISÓRIO` no código (`ExperienceRules.ReductionPercents` e `ExperienceRules.FreeLevelGap`).

| Nível do jogador − nível do monstro | Ganho |
| --- | --- |
| 2 ou menos (inclusive monstro acima) | 100 % |
| 3 | 75 % |
| 4 | 50 % |
| 5 | 25 % |
| 6 ou mais | 10 % |

Arredondado para baixo, com mínimo 1 (quando a experiência do monstro e a porcentagem são maiores que 0). Monstro acima do nível do jogador dá 100 %, sem bônus.

**Raciocínio:** as faixas da região têm 2 ou 3 níveis por zona; até 2 níveis de diferença não pune quem caça na própria zona, e a queda forte a partir de 3 empurra para a zona seguinte sem zerar o ganho.

## Tempo de caça por nível, sem missões

Premissas provisórias: o ciclo por abate soma luta, caminhada e descanso; o alvo é o típico do nível. Os níveis 8 e 9 usam monstros que ainda não têm dados (estimativa de 55 e 60 de experiência).

| Nível | Alvo típico | Exp. por abate | Ciclo | Exp. por hora | Para subir | Tempo |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Coelho-de-chifre 1 | 6 | 25 s | 864 | 150 | ~10 min |
| 2 | Javali do campo 2 | 19 | 40 s | 1 710 | 400 | ~14 min |
| 3 | Javali do campo 3 | 23 | 40 s | 2 070 | 750 | ~22 min |
| 4 | Saqueador 4 | 35 | 45 s | 2 800 | 1 200 | ~26 min |
| 5 | Saqueador 5 | 40 | 45 s | 3 200 | 1 750 | ~33 min |
| 6 | Saqueador 6 | 45 | 45 s | 3 600 | 2 400 | ~40 min |
| 7 | Saqueador 7 | 50 | 45 s | 4 000 | 3 150 | ~47 min |
| 8 | Monstro nível 8 (estimado) | 55 | 45 s | 4 400 | 4 000 | ~55 min |
| 9 | Monstro nível 9 (estimado) | 60 | 45 s | 4 800 | 4 950 | ~62 min |

Total sem missões, do 1 ao 10: cerca de **5 h**. Com as missões dando cerca de 70 %, a caça dentro da região fica em cerca de **1 h 30**, o que mantém a experiência "principalmente de missões" (**decidido**) sem travar quem pula uma missão.

## Perda na morte

`deathLossPercent = 10` em todos os níveis de `data/levels.json`: a perda é `floor(experienceToNext × 10 / 100)`, limitada à experiência atual (nunca negativa, nunca cai de nível, nenhum item perdido).

| Nível | Para o próximo | Perda máxima |
| --- | --- | --- |
| 1 | 150 | 15 |
| 5 | 1 750 | 175 |
| 10 | 6 000 | 600 |
| 20 | 22 000 | 2 200 |
| 29 | 44 950 | 4 495 |
| 30 | 0 | 0 |

**Raciocínio:** "uma parte da experiência do nível atual" (**decidido**), leve para o teste com amigos: no nível 5 são 175, cerca de 3 min de caça. No 30 a perda é 0 porque a experiência para de subir. O campo é por nível para a punição poder crescer com o nível mudando só `data/`.

## Renascimento

- **Onde:** o primeiro ponto `renascimento` da zona inicial (`vila-de-tharn`, a cidade da única região carregada); sem esse ponto, a `entrada`. Com uma região só, a cidade da região é a zona inicial; o mapa de renascimento por região entra com o Bosque de Ysmer.
- **Como:** por pedido do jogador morto (`RespawnRequest`), pela mesma mecânica da troca de zona; não há renascimento automático por tempo.
- **Estado:** vida e mana cheias (indicado como provisório na issue), fora de combate e sem alvo.
- **Entrar morto:** quem desconectou com vida 0 entra direto no ponto de renascimento, cheio, sem nova perda (a perda já foi aplicada e salva na morte). Evita personagem preso morto ao reconectar.

## Salvamentos

Além dos gatilhos de antes (desconexão, troca de zona, a cada minuto, parada limpa), a morte, a subida de nível e o renascimento salvam: são as mudanças de progresso que não se quer perder numa queda do servidor.

## Pontos para revisar

- Se a curva quadrática dos níveis 1 a 10 (18 750 no total) combina com o tamanho das missões da região quando a 6.3 fixar a experiência de cada uma.
- Se a premissa de 70 % missões e 30 % monstros é a desejada, e se 5 h de caça pura do 1 ao 10 está bom.
- Os ciclos por abate (25 a 45 s) e os alvos típicos de cada nível, quando houver teste com jogadores.
- A tabela de redução (degraus em 3, 4, 5 e 6 níveis) e o piso de 10 %.
- Se 10 % da experiência do nível é leve demais ou pesado demais como punição; se a porcentagem deve crescer com o nível.
- Se o renascimento deve ter vida e mana parciais, um tempo de espera ou um custo.
- A curva dos níveis 10 a 30 (hoje só a fórmula), com as regiões 2 e 3.
- Os monstros dos níveis 8 e 9 (estimados aqui com 55 e 60 de experiência).
