# Valores provisórios dos monstros (Pastos do Moinho)

Data: 2026-12-02

Status: **proposta provisória, a revisar pelo Lucas**. Entraram com a tarefa 3.4 (issue #54). Os números de cada monstro estão em `data/monsters.json` (`"provisorio": true`) e trocam editando só `data/`. Os pontos de monstro dos Pastos do Moinho são gerados por `tools/gerar-zonas-rascunho.cs` (o mapa tem a propriedade `provisorio`). Os valores de sistema da IA ficam no código, marcados como `PROVISÓRIO` (`MonsterAiOptions`, `TilePathfinder.DefaultMaxExpandedNodes`). As regras técnicas estão em `docs/tecnico/monstros.md`.

O que já é **decidido** e não muda aqui:

- Os três monstros dos Pastos do Moinho, as faixas de nível e o comportamento de cada um (tabela de `docs/design/2026-12-01-regiao-campos-de-tharn.md`): Coelho-de-chifre 1–2, passivo e foge; Javali do campo 2–4, ataca se for atacado; Saqueador 2–7, agressivo e em grupo de 2 ou 3.
- Números de conteúdo em `data/`, comportamento em código, ligados pelo id (item 9 do plano técnico).
- A Vila de Tharn é zona segura: nenhum monstro entra nela.

## Números dos monstros (`data/monsters.json`)

| Campo | Coelho-de-chifre (1–2, passivo) | Javali do campo (2–4, defensivo) | Saqueador (2–7, agressivo) |
| --- | --- | --- | --- |
| `maxHp` / por nível | 30 / 6 | 50 / 10 | 45 / 8 |
| `physicalAttack` / por nível | 2 / 1 | 10 / 3 | 11 / 3 |
| `magicAttack` / por nível | 0 / 0 | 0 / 0 | 0 / 0 |
| `physicalDefense` / por nível | 2 / 1 | 3 / 1 | 4 / 1 |
| `magicDefense` / por nível | 1 / 1 | 2 / 1 | 3 / 1 |
| `basicAttack` | `fisico` | `fisico` | `fisico` |
| `attackIntervalMs` | 2000 | 1800 | 1600 |
| `attackRangeTiles` | 1 | 1 | 1 |
| `stepDurationMs` | 300 | 350 | 300 |
| `perceptionRadiusTiles` | 0 | 0 | 5 |
| `chaseRadiusTiles` | 10 | 10 | 12 |
| `respawnMs` | 20000 | 30000 | 45000 |
| `experience` / por nível | 6 / 2 | 15 / 4 | 20 / 5 |

Monstros não têm mana nem regeneração: a mana máxima é 1 só porque o `Vitals` exige, e a vida só volta quando o monstro volta ao ponto ou reaparece.

### Nos níveis da faixa

Valor no nível N = nível 1 + ganho × (N − 1) (`MonsterData.StatsAt` e `ExperienceAt`).

| Monstro | Nível | Vida | Ataque físico | Defesa física / mágica | Experiência |
| --- | --- | --- | --- | --- | --- |
| Coelho-de-chifre | 1 | 30 | 2 | 2 / 1 | 6 |
| Coelho-de-chifre | 2 | 36 | 3 | 3 / 2 | 8 |
| Javali do campo | 2 | 60 | 13 | 4 / 3 | 19 |
| Javali do campo | 3 | 70 | 16 | 5 / 4 | 23 |
| Javali do campo | 4 | 80 | 19 | 6 / 5 | 27 |
| Saqueador | 2 | 53 | 14 | 5 / 4 | 25 |
| Saqueador | 3 | 61 | 17 | 6 / 5 | 30 |
| Saqueador | 4 | 69 | 20 | 7 / 6 | 35 |
| Saqueador | 5 | 77 | 23 | 8 / 7 | 40 |
| Saqueador | 6 | 85 | 26 | 9 / 8 | 45 |
| Saqueador | 7 | 93 | 29 | 10 / 9 | 50 |

### Raciocínio

Contas com os atributos provisórios das classes da 3.2 (`docs/design/2026-12-02-valores-provisorios-atributos.md`) e a fórmula da 3.3 (dano = ataque do tipo − defesa do mesmo tipo, ±10 %, mínimo 1; `docs/design/2026-12-02-valores-provisorios-combate.md`), sempre com o dano base (sem a variação).

- **Coelho:** alvo de quem acabou de chegar. O DK nível 1 (físico 12) tira 10 do coelho nível 1 (defesa física 2): 3 golpes, com ataques em 0, 1,5 e 3 s. O Mago nível 1 (mágico 16 contra defesa mágica 1) tira 15 e mata em 2 golpes (a conta do plano dizia 3; com a fórmula final são 2). O ataque é baixo só para o campo existir: o passivo nunca ataca. O passo de 300 ms é mais lento que o do jogador (250 ms), para a fuga não tornar o coelho inalcançável.
- **Javali:** luta de verdade para o nível 2. No nível 2 (vida 60, físico 13, defesa física 4, mágica 3), o DK nível 1 tira 8 por golpe: 8 golpes, cerca de 10,5 s, levando 3 a cada 1,8 s (cerca de 18 a 20 dos 120). O Mago nível 1 tira 13 e mata em 5 golpes, cerca de 6,4 s, levando 9 por golpe (de 36 a 45 dos 70, conforme o javali chega a golpear 4 ou 5 vezes): perigoso, mas vencível. Passo de 350 ms porque é pesado.
- **Saqueador:** o perigo dos Pastos, em grupo. No nível 2 (vida 53, físico 14, defesa física 5, mágica 4), cada um tira 4 de um DK nível 1 e 10 de um Mago nível 1. O DK nível 1 precisa de 8 golpes (cerca de 10,5 s) para derrubar um; nesse tempo um grupo de 3 tira perto de 84 dos 120 dele. O Mago nível 1 mata um em 5 golpes, mas cai em cerca de 3 s diante de três. Um grupo de 3 vence quem está no nível 1; chegar no nível 2 ou 3, ou ir em grupo, equilibra. Percepção de 5 tiles, menor que a tela, para dar tempo de ver o grupo antes de ser notado; perseguição de 12 tiles a partir do ponto.
- **Intervalos 1600–2000 ms:** um pouco mais lentos que os das classes (1200–1600 ms), para o jogador ter vantagem no ritmo.
- **Reaparecimento 20/30/45 s:** quanto mais forte, mais demora; numa zona de até 60 jogadores, o campo não fica vazio por muito tempo.
- **Experiência 6/15/20 (+2/+4/+5 por nível):** proporcional ao tempo de luta. Passou a ser usada na 3.5, sem mudança nos números; a revisão contra a curva de experiência (tempo de caça por nível, redução contra monstro abaixo do nível) está em `docs/design/2026-12-02-valores-provisorios-progressao.md`.

## Pontos de monstro nos Pastos do Moinho

Esta tabela foi substituída pela distribuição da tarefa 8.1e, em `docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md`; fica aqui como histórico.

A distribuição final é da tarefa 8.1e; esta é só para o marco ser jogável. A chegada da Vila fica no tile (79, 155); todos os pontos ficam fora dos setores vizinhos desse tile (colunas 48 a 95 com fileiras 128 a 159), mesmo somando o raio de vagar, para quem chega não ver um monstro de cara. Todos os tiles no raio de vagar são livres no rascunho atual (longe das cercas, do moinho e das saídas). Conferido por `TharnDraftZonesTests`.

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
