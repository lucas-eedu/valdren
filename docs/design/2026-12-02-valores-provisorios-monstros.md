# Valores provisórios dos monstros e chefes dos Campos de Tharn

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Os três monstros dos Pastos do Moinho entraram com a tarefa 3.4 (issue #54); os outros cinco monstros, os dois chefes, as skills de monstro e o tamanho de grupo entraram com a tarefa 8.3 (issue #78). Os números de cada monstro estão em `data/monsters.json` e os das skills de monstro em `data/skills.json` (os dois com `"provisorio": true`); trocam editando só `data/`. Os pontos de monstro dos Pastos do Moinho são gerados por `tools/gerar-zonas-rascunho.cs` (o mapa tem a propriedade `provisorio`). Os valores de sistema da IA ficam no código, marcados como `PROVISÓRIO` (`MonsterAiOptions`, `TilePathfinder.DefaultMaxExpandedNodes`, a vez da skill em `Zone.TryMonsterAttack`). As regras técnicas estão em `docs/tecnico/monstros.md`.

O que já é **decidido** e não muda aqui:

- Os oito monstros e os dois chefes dos Campos de Tharn, com nome, faixa de nível e comportamento (tabela de `docs/design/2026-12-01-regiao-campos-de-tharn.md`): Coelho-de-chifre 1–2, passivo e foge; Javali do campo 2–4, ataca se for atacado; Saqueador 2–7, agressivo e em grupo de 2 ou 3; Saqueador arqueiro 4–7, ataca de longe; Lobo das colinas 5–7, em bando; Morto das Granjas 6–8, lento e resistente; Acólito do culto 7–10, mágico e enfraquece o alvo; Guardião de pedra 8–10, lento e forte, guarda o santuário; Brask, o Meio-Nome (chefe, nível 5), feito para 1 jogador e mais fácil em grupo; Arauto Cinzento (chefe, nível 10), para grupo de 2 a 4.
- Números de conteúdo em `data/`, comportamento em código, ligados pelo id (item 9 do plano técnico).
- A Vila de Tharn é zona segura: nenhum monstro entra nela.
- A maior parte da experiência vem das missões.

Só os números, os textos das skills de monstro e as regras de sistema marcadas abaixo são provisórios.

## Números dos monstros (`data/monsters.json`)

Formato: valor no nível 1 / ganho por nível; `—` é 0.

| Id / nome | Faixa, comportamento | Vida | At. físico | At. mágico | Def. física | Def. mágica | Ataque básico, intervalo (ms), alcance | Passo (ms) | Percepção / perseguição | Reaparece | Experiência | Grupo |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `coelho-de-chifre` Coelho-de-chifre | 1–2, passivo | 30 / 6 | 2 / 1 | — | 2 / 1 | 1 / 1 | físico, 2000, 1 | 300 | 0 / 10 | 20 s | 6 / 2 | — |
| `javali-do-campo` Javali do campo | 2–4, defensivo | 50 / 10 | 10 / 3 | — | 3 / 1 | 2 / 1 | físico, 1800, 1 | 350 | 0 / 10 | 30 s | 15 / 4 | — |
| `saqueador` Saqueador | 2–7, agressivo | 45 / 8 | 11 / 3 | — | 4 / 1 | 3 / 1 | físico, 1600, 1 | 300 | 5 / 12 | 45 s | 20 / 5 | 2 a 3 |
| `saqueador-arqueiro` Saqueador arqueiro | 4–7, agressivo | 35 / 7 | 12 / 3 | — | 3 / 1 | 3 / 1 | físico, 1800, **5** | 300 | 6 / 12 | 45 s | 20 / 5 | — |
| `lobo-das-colinas` Lobo das colinas | 5–7, agressivo | 40 / 8 | 12 / 3 | — | 3 / 1 | 3 / 1 | físico, 1400, 1 | 250 | 6 / 12 | 40 s | 18 / 5 | 3 a 4 |
| `morto-das-granjas` Morto das Granjas | 6–8, agressivo | 80 / 12 | 14 / 3 | — | 6 / 2 | 5 / 1 | físico, 2200, 1 | **500** | 4 / 10 | 50 s | 30 / 7 | — |
| `acolito-do-culto` Acólito do culto | 7–10, agressivo | 45 / 7 | — | 14 / 3 | 4 / 1 | 8 / 2 | **mágico**, 2000, 3 | 300 | 5 / 12 | 50 s | 28 / 7 | — |
| `guardiao-de-pedra` Guardião de pedra | 8–10, agressivo | 120 / 16 | 20 / 4 | — | 8 / 2 | 6 / 2 | físico, 2400, 1 | **550** | 4 / **6** | 60 s | 40 / 9 | — |
| `brask-o-meio-nome` Brask, o Meio-Nome (chefe) | 5–5, agressivo | 260 / — | 22 / — | — | 12 / — | 6 / — | físico, 1600, 1 | 300 | 5 / 6 | 120 s | 150 / — | — |
| `arauto-cinzento` Arauto Cinzento (chefe) | 10–10, agressivo | 1200 / — | — | 50 / — | 22 / — | 26 / — | mágico, 2000, 3 | 350 | 6 / 10 | 300 s | 600 / — | — |

- Skills: só o Acólito, com `skills: ["marca-da-fraqueza", "lanca-de-cinza"]` (ver abaixo).
- Chefes: `boss: true` em Brask e no Arauto Cinzento; são os únicos alvos possíveis de objetivo `chefe` nas missões. O comportamento único deles (fases, ajudantes, skills próprias e a perseguição curta do Brask) entrou na tarefa 8.7: ver `docs/design/2026-12-02-valores-provisorios-chefes.md`. A perseguição do Brask é 6 desde a #148 (era 8; antes da 8.7, 10), para caber no carimbo do acampamento do Vau gerado; a regra "persegue mais longe que o Guardião" vale só para os monstros comuns.
- Grupo: `minGroupSize` e `maxGroupSize` no Saqueador (2 e 3) e no Lobo (3 e 4).

Monstros não têm mana nem regeneração: a mana máxima é 1 só porque o `Vitals` exige, e a vida só volta quando o monstro volta ao ponto ou reaparece.

### Nos níveis da faixa

Valor no nível N = nível 1 + ganho × (N − 1) (`MonsterData.StatsAt` e `ExperienceAt`). Os chefes têm ganho 0 e nível fixo: os números do arquivo já são os do nível deles.

| Monstro | Nível | Vida | Ataque físico | Ataque mágico | Defesa física / mágica | Experiência |
| --- | --- | --- | --- | --- | --- | --- |
| Coelho-de-chifre | 1 | 30 | 2 | 0 | 2 / 1 | 6 |
| Coelho-de-chifre | 2 | 36 | 3 | 0 | 3 / 2 | 8 |
| Javali do campo | 2 | 60 | 13 | 0 | 4 / 3 | 19 |
| Javali do campo | 3 | 70 | 16 | 0 | 5 / 4 | 23 |
| Javali do campo | 4 | 80 | 19 | 0 | 6 / 5 | 27 |
| Saqueador | 2 | 53 | 14 | 0 | 5 / 4 | 25 |
| Saqueador | 3 | 61 | 17 | 0 | 6 / 5 | 30 |
| Saqueador | 4 | 69 | 20 | 0 | 7 / 6 | 35 |
| Saqueador | 5 | 77 | 23 | 0 | 8 / 7 | 40 |
| Saqueador | 6 | 85 | 26 | 0 | 9 / 8 | 45 |
| Saqueador | 7 | 93 | 29 | 0 | 10 / 9 | 50 |
| Saqueador arqueiro | 4 | 56 | 21 | 0 | 6 / 6 | 35 |
| Saqueador arqueiro | 7 | 77 | 30 | 0 | 9 / 9 | 50 |
| Lobo das colinas | 5 | 72 | 24 | 0 | 7 / 7 | 38 |
| Lobo das colinas | 7 | 88 | 30 | 0 | 9 / 9 | 48 |
| Morto das Granjas | 6 | 140 | 29 | 0 | 16 / 10 | 65 |
| Morto das Granjas | 8 | 164 | 35 | 0 | 20 / 12 | 79 |
| Acólito do culto | 7 | 87 | 0 | 32 | 10 / 20 | 70 |
| Acólito do culto | 10 | 108 | 0 | 41 | 13 / 26 | 91 |
| Guardião de pedra | 8 | 232 | 48 | 0 | 22 / 20 | 103 |
| Guardião de pedra | 10 | 264 | 56 | 0 | 26 / 24 | 121 |
| Brask, o Meio-Nome | 5 | 260 | 22 | 0 | 12 / 6 | 150 |
| Arauto Cinzento | 10 | 1200 | 0 | 50 | 22 / 26 | 600 |

### Raciocínio

Contas com os atributos provisórios das classes da 3.2 (`docs/design/2026-12-02-valores-provisorios-atributos.md`) e a fórmula da 3.3 (dano = ataque do tipo − defesa do mesmo tipo, ±10 %, mínimo 1; `docs/design/2026-12-02-valores-provisorios-combate.md`), sempre com o dano base (sem a variação) e sem bônus de equipamento.

- **Coelho:** alvo de quem acabou de chegar. O DK nível 1 (físico 12) tira 10 do coelho nível 1 (defesa física 2): 3 golpes, com ataques em 0, 1,5 e 3 s. O Mago nível 1 (mágico 16 contra defesa mágica 1) tira 15 e mata em 2 golpes (a conta do plano dizia 3; com a fórmula final são 2). O ataque é baixo só para o campo existir: o passivo nunca ataca. O passo de 300 ms é mais lento que o do jogador (250 ms), para a fuga não tornar o coelho inalcançável.
- **Javali:** luta de verdade para o nível 2. No nível 2 (vida 60, físico 13, defesa física 4, mágica 3), o DK nível 1 tira 8 por golpe: 8 golpes, cerca de 10,5 s, levando 3 a cada 1,8 s (cerca de 18 a 20 dos 120). O Mago nível 1 tira 13 e mata em 5 golpes, cerca de 6,4 s, levando 9 por golpe (de 36 a 45 dos 70, conforme o javali chega a golpear 4 ou 5 vezes): perigoso, mas vencível. Passo de 350 ms porque é pesado.
- **Saqueador:** o perigo dos Pastos, em grupo. No nível 2 (vida 53, físico 14, defesa física 5, mágica 4), cada um tira 4 de um DK nível 1 e 10 de um Mago nível 1. O DK nível 1 precisa de 8 golpes (cerca de 10,5 s) para derrubar um; nesse tempo um grupo de 3 tira perto de 84 dos 120 dele. O Mago nível 1 mata um em 5 golpes, mas cai em cerca de 3 s diante de três. Um grupo de 3 vence quem está no nível 1; chegar no nível 2 ou 3, ou ir em grupo, equilibra. Percepção de 5 tiles, menor que a tela, para dar tempo de ver o grupo antes de ser notado; perseguição de 12 tiles a partir do ponto. Na 8.3 os números não mudaram (no nível 7, vida 93 e físico 29, ele serve às Granjas); ganhou só o tamanho de grupo 2 a 3, que é o "grupo de 2 ou 3" decidido e o que os quatro pontos dos Pastos já usam (2, 3, 2 e 3).
- **Saqueador arqueiro (alcance 5, vida menor, percepção 6):** "ataca de longe". O alcance fica perto do do Mago (5) e abaixo do do Arqueiro (6), para o Arqueiro ainda ter vantagem; a vida menor que a do Saqueador é a contrapartida; a percepção maior que o alcance faz ele notar o jogador antes de atirar.
- **Lobo das colinas (passo 250, intervalo 1400, grupo 3 a 4):** "em bando". Rápido como o jogador (não dá para fugir a pé), com golpes mais frequentes e mais fracos; o bando de 3 a 4 é maior que o grupo de saqueadores.
- **Morto das Granjas (passo 500, vida alta, defesa física 6/+2):** "lento, resistente". No nível 6 tem 140 de vida e defesa física 16 (o Saqueador no nível 6 tem 9). O DK nível 6 (físico 27) precisa de cerca de 13 golpes; o Mago nível 6 (mágico 36 contra 10) de 6. Uma defesa física maior que 6/+2 deixava o DK tirando de 1 a 5 por golpe.
- **Acólito do culto (mágico, alcance 3, as 2 skills):** "mágico, enfraquece o alvo". Ataque básico mágico, a meia distância, abrindo a luta com o debuff e alternando com a Lança de cinza. Contra o DK nível 7 (defesa mágica 18): básico 14, lança 26.
- **Guardião de pedra (lento, forte, perseguição 6):** "lento e forte; guarda o santuário". Maior ataque físico da região fora os chefes (48 no nível 8), passo de 550 ms (o Mago consegue se afastar) e perseguição curta, para não se afastar do santuário. Defesa física 8/+2 para o DK nível 8 (físico 33) ainda tirar 11 por golpe.
- **Brask, o Meio-Nome (nível 5, 260 de vida, físico 22):** "feito para 1 jogador; mais fácil em grupo". O Arqueiro nível 5 vence em cerca de 18 s levando 8 por golpe; o Healer fica no limite e se cura; o Mago nível 5 perde parado (14 por golpe contra 102 de vida) e vence se afastando (o passo dele é 250 ms, o de Brask 300) ou com as skills; o DK quase não leva dano. Em grupo cai rápido.
- **Arauto Cinzento (nível 10, 1200 de vida, mágico 50):** "grupo de 2 a 4". Um DK sozinho tira cerca de 11 por segundo e leva cerca de 13 por segundo com 246 de vida, então não vence sozinho; um grupo de 3 do nível 10 tira cerca de 50 por segundo e derruba em 25 a 30 s.
- **Chefes com ganho por nível 0 e `minLevel = maxLevel`:** nível fixo da tabela; os números do arquivo já são os do nível do chefe, fáceis de revisar.
- **Intervalos 1400–2400 ms:** os monstros comuns ficam um pouco mais lentos que as classes (1200–1600 ms), para o jogador ter vantagem no ritmo; o Lobo é a exceção do bando e o Guardião o extremo lento.
- **Reaparecimento:** 20 a 60 s nos comuns, quanto mais forte, mais demora; Brask volta em 2 min (é de missão e de um jogador só, para não fazer fila); o Arauto em 5 min ("aparece de novo a cada poucos minutos"; a issue sugere 5).
- **Experiência:** 6/15/20 nos três da 3.4 e de 18 a 40 de base (+5 a +9 por nível) nos novos, proporcional ao tempo de luta; os chefes valem 150 e 600, cerca de 3 a 6 monstros fortes da faixa, sabendo que a maior parte da experiência vem das missões. A revisão contra a curva de experiência está em `docs/design/2026-12-02-valores-provisorios-progressao.md`.

## Skills de monstro (`data/skills.json`)

Skills sem `classId`, no fim do arquivo: nunca são liberadas nem ensinadas a jogador e só servem à lista `skills` de um monstro. Seguem as mesmas regras de alcance, linha de visão e recarga das skills do jogador (tarefa 4.1), sem mana (`manaCost` 0) e só com o alvo `inimigo` (o jogador perseguido). `requiredLevel` 1 é exigido pelo formato e não é lido.

| Id | Nome | Descrição | Alvo, alcance, recarga, mana | Efeitos | Motivo |
| --- | --- | --- | --- | --- | --- |
| `marca-da-fraqueza` | Marca da fraqueza | "O acólito traça no alvo a marca do culto, e a força dele míngua por alguns segundos." | inimigo, 4, 16000 ms, 0 | `debuff` `physicalAttack` −20 % e `debuff` `magicAttack` −20 %, 8000 ms cada | "Enfraquece o alvo": tira força de qualquer classe (física ou mágica); dura metade da recarga. |
| `lanca-de-cinza` | Lança de cinza | "Um dardo de cinza quente, arremessado pela mão do acólito." | inimigo, 4, 8000 ms, 0 | `dano` `magico`, `power` 6, `attackPercent` 120 | Dano mágico um pouco acima do básico a cada 8 s; alcance 4, um a mais que o básico, para ele usar ao se aproximar. |

Ordem no Acólito: `["marca-da-fraqueza", "lanca-de-cinza"]` (abre com o debuff). Nomes e textos no tom sério e do culto da região (`docs/design/2026-12-01-mundo-e-historia.md`).

## Regras de sistema da 8.3 (código, comentário `PROVISÓRIO`)

| Regra | Escolha | Motivo |
| --- | --- | --- |
| Quando a IA usa skill | Na vez do ataque (agora ≥ próximo ataque), a primeira skill da lista com recarga vencida, alvo no alcance dela e com visão; **a skill ocupa a vez do ataque básico** (o próximo ataque fica para agora + `attackIntervalMs`). Nenhuma serve: ataque básico como antes. | Reusa o ritmo do monstro e as regras da 4.1; troca-se a preferência reordenando a lista nos dados. |
| Skill de monstro | Na IA comum, só alvo `inimigo` (o jogador perseguido), sem mana | É o que a issue pede (dano e enfraquecer). Buff próprio e área entraram na 8.7, só para chefe: ver `docs/design/2026-12-02-valores-provisorios-chefes.md`. |
| Tamanho de grupo | Faixa da `quantidade` do ponto, conferida na montagem da zona e em `ZoneContentTests` | Põe "em grupo" nos dados sem mexer na distribuição (tarefas 8.1a a 8.1e). "Em grupo" continua sendo o comportamento que já existe: os membros do mesmo ponto entram juntos no combate. |

## Pontos de monstro nos Pastos do Moinho

Esta tabela foi substituída pela distribuição da tarefa 8.1e, em `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md`; fica aqui como histórico. Desde a #147 as posições nos Pastos mudaram de novo, com a zona do gerador v2 (96×96, mesmos ids, quantidades, raios e níveis): ver `docs/design/2026-12-03-valores-provisorios-pastos-do-moinho-v2.md`. Os monstros novos da 8.3 ainda não têm ponto em mapa: Colinas, Granjas, Vau e Orla são das tarefas 8.1.

> **Nota (2026-12-03, issue #150):** os pontos dos Mortos das Granjas, dos saqueadores e dos arqueiros nas Granjas Queimadas mudaram de posição com a zona do gerador v2 (96×96); os ids, as quantidades, os raios e os níveis são os mesmos. Ver `docs/design/2026-12-03-valores-provisorios-granjas-queimadas-v2.md`.

A distribuição final é da tarefa 8.1e; esta é só para o marco ser jogável. A chegada da Vila fica no tile (79, 155) (rascunho anterior); todos os pontos ficam fora dos setores vizinhos desse tile (colunas 48 a 95 com fileiras 128 a 159), mesmo somando o raio de vagar, para quem chega não ver um monstro de cara. Todos os tiles no raio de vagar são livres no rascunho atual (longe das cercas, do moinho e das saídas). Conferido por `TharnDraftZonesTests`.

| Ponto (tile) | `id` | `quantidade` | `raio` | `nivel` | Motivo |
| --- | --- | --- | --- | --- | --- |
| (110, 140) | `coelho-de-chifre` | 3 | 3 | 1 | Perto da vila, a leste da trilha |
| (30, 138) | `coelho-de-chifre` | 2 | 3 | 2 | Perto da vila, a oeste da trilha |
| (40, 85) | `javali-do-campo` | 2 | 3 | 2 | Meio da zona, oeste |
| (125, 70) | `javali-do-campo` | 2 | 3 | 3 | Meio da zona, leste, perto do moinho |
| (60, 20) | `saqueador` | 3 | 2 | 2 | Grupo de 3 ao norte, acima da cerca |
| (110, 25) | `saqueador` | 2 | 2 | 3 | Grupo de 2 ao norte, perto da saída para o Vau |

São 14 monstros na zona.

## Valores de sistema da IA (código)

| Valor | Escolha | Onde fica | Motivo |
| --- | --- | --- | --- |
| Pausa entre passos de vagar | sorteada em [2000, 5000] ms | `MonsterAiOptions` | "Passos curtos e aleatórios" sem o campo parecer agitado. |
| Raio de vagar | `raio` do ponto + 3 tiles | `MonsterAiOptions.WanderExtraRadiusTiles` | Fica perto do ponto, como pede a issue. |
| Limite do A* | 1024 tiles expandidos, numa caixa de `chaseRadiusTiles` + 2 tiles em volta do ponto | `TilePathfinder.DefaultMaxExpandedNodes`, `MonsterAiOptions` | Custo previsível por passo com 60 jogadores por zona; o monstro nunca precisa de caminho além do raio de perseguição. |
| Duração da fuga | enquanto o coelho estiver em combate (5 s depois do último golpe, `CombatTimeoutMs`) | `Zone` | Reusa o tempo de combate da 3.3, sem número novo. |
| Ataque a monstro voltando | não acontece (sem dano e sem mensagem) | `Zone` | "Ignora ataques no caminho" da issue; impede matar de graça um monstro que não reage. |
| Vida ao voltar | cheia ao chegar ao tile do ponto | `Zone` | Pedido da issue ("recupera a vida"). |
| Monstro inativo no meio da volta | fica parado até um jogador chegar perto | `Zone` | Regra da issue: sem jogador por perto, nada de IA. |
| Tiles de saída | bloqueados para monstros | `Zone` | Monstros não usam saídas. |
| Morte de criatura de `AddCreature` | continua como na 3.3 (fica com vida 0, sem sumir) | `Zone` | Só monstros de ponto têm morte e reaparecimento; os testes da 3.3 não mudam. |

## Pontos para revisar

- Se o grupo de 3 saqueadores no nível 2 é forte demais para quem sai da vila no nível 1 (hoje ele vence qualquer classe sozinha no nível 1).
- Se o Mago matar o coelho nível 1 em 2 golpes deixa o começo fácil demais para ele.
- Se 5 tiles de percepção e 12 de perseguição dão tempo de reagir ao grupo de saqueadores.
- Se os tempos de reaparecimento seguram o campo cheio com muitos jogadores.
- A experiência: já usada desde a 3.5 e revisada junto com a curva em `docs/design/2026-12-02-valores-provisorios-progressao.md` (os pontos para revisar dela ficam lá).
- Se o alcance 5 do Saqueador arqueiro tira a vantagem do Arqueiro (alcance 6) ou incomoda demais o Mago (alcance 5).
- Se o bando de 3 a 4 lobos rápidos (passo 250) é forte demais nos níveis 5 a 7, já que não dá para fugir deles a pé.
- Se o Morto das Granjas está resistente demais para o DK (cerca de 13 golpes no nível 6).
- Se a Marca da fraqueza (−20 % nos dois ataques por 8 s, a cada 16 s) pesa demais nas lutas contra mais de um acólito.
- Se a regra "a skill ocupa a vez do ataque básico" deixa o Acólito fraco ou forte demais; a alternativa é a skill ter ritmo próprio, fora do intervalo do básico.
- Se Brask (nível 5, 260 de vida) fica no ponto certo de "feito para 1 jogador" para o Mago e o Healer.
- Se o Arauto (1200 de vida, mágico 50) precisa mesmo de 3 jogadores do nível 10, ou se 2 já bastam como a tabela decidida pede ("grupo de 2 a 4").
- Os reaparecimentos de 2 e 5 min dos chefes.
- Fases e comportamento único dos chefes entraram na tarefa 8.7: ver `docs/design/2026-12-02-valores-provisorios-chefes.md`.
