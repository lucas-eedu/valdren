# Monstros: surgimento e IA

Data: 2026-12-02

Status: regras técnicas da tarefa 3.4 (issue #54), com as skills de monstro e o tamanho de grupo da tarefa 8.3 (issue #78) e a fase dos chefes da tarefa 8.7 (issue #84, regras em `docs/tecnico/chefes.md`). Aplica o que está **decidido**: números de conteúdo em `data/`, comportamento em código, ligados pelo id (item 9 do plano técnico); faixas e comportamentos da tabela de monstros da região (`docs/design/2026-12-01-regiao-campos-de-tharn.md`); servidor decide tudo e as regras ficam testáveis sem rede. Os números são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-monstros.md`.

Sem mudança de protocolo (versão 7 na 3.4; a 8.3 também não muda o protocolo, que segue na 18) e sem migração de banco: nada de monstro é gravado.

## Onde está o código

| Parte | Arquivo |
| --- | --- |
| Números do monstro e cálculo por nível (`MonsterData.StatsAt`, `ExperienceAt`) | `src/Valdren.Shared/Data/MonsterData.cs` |
| Pontos `monstro` do mapa (`ZonePoint.Quantity`, `Radius`, `Level`) | `src/Valdren.Shared/World/ZonePoint.cs`, `TmjZoneReader.cs` |
| Busca de caminho (`TilePathfinder`, `TileBounds`) | `src/Valdren.Shared/World/TilePathfinder.cs` |
| Vida cheia ao voltar (`Vitals.RestoreFull`) | `src/Valdren.Shared/Stats/Vitals.cs` |
| Estados (`MonsterState`) | `src/Valdren.Server/World/MonsterState.cs` |
| Valores de sistema da IA (`MonsterAiOptions`) | `src/Valdren.Server/World/MonsterAiOptions.cs` |
| Ponto resolvido, membros e reaparecimentos (`MonsterSpawnPoint`) | `src/Valdren.Server/World/MonsterSpawnPoint.cs` |
| Decisões puras: passo de vagar, de fuga, pausa, reação (`MonsterAi`) | `src/Valdren.Server/World/MonsterAi.cs` |
| Surgimento, IA no ciclo, ataque, morte, reaparecimento | `src/Valdren.Server/World/Zone.Monsters.cs` (parte `partial` da `Zone`) |
| Uso de skill pela IA (`TryMonsterSkill`) e efeitos de skill em jogador | `src/Valdren.Server/World/Zone.Skills.cs` |
| Comportamento de chefe (fases, ajudantes, alvo por dano, skill de área) | `src/Valdren.Server/World/Bosses/`, `src/Valdren.Server/World/Zone.Bosses.cs` (ver `docs/tecnico/chefes.md`) |

## Surgimento

- Ao montar a zona (`Zone.FromMap`, chamado pelo `WorldLoader` com os dados do jogo), cada ponto `monstro` do mapa é resolvido contra `data/monsters.json` e vira um `MonsterSpawnPoint` (tile, monstro, nível, quantidade, raio e as skills do monstro já resolvidas em `SkillData`, na ordem da lista `skills`). Id inexistente, nível fora da faixa, `quantidade` fora do tamanho de grupo do monstro (`minGroupSize`–`maxGroupSize`, quando ele os tem), tile bloqueado ou dentro de saída, ponto em zona segura ou mapa com ponto `monstro` sem dados do jogo: `ArgumentException`, que o `WorldLoader` transforma em erro de carga (código de saída 3). Ver `docs/tecnico/formato-de-zona.md`.
- Cada ponto faz surgir `quantidade` monstros. Cada um vai para um tile sorteado entre os tiles livres a no máximo `raio` (Chebyshev) do ponto, fora de qualquer saída; o próprio ponto conta. Monstros podem dividir o tile (entidades não se bloqueiam).
- O monstro é uma entidade sem sessão, `Kind = Monster`, com o nome e o nível do ponto, os atributos de `MonsterData.StatsAt(nível)`, vida cheia e o `basicAttack` dos dados. Começa vagando. Quem vê o tile recebe `EntitySpawned`.
- O sorteio do comportamento (tile de surgimento, passo e pausa de vagar) é um `ICombatRandom` próprio, separado do sorteio do dano, injetável nos testes.
- `Zone.AddCreature` continua como na 3.3: criatura parada, sem IA, sem ataque e sem reaparecimento.

## Ordem do passo da zona

1. Movimento dos jogadores (e pedidos de troca de zona).
2. Reaparecimentos vencidos.
3. IA e movimento dos monstros **ativos**.
4. Pedidos de skill dos jogadores (ver `docs/tecnico/skills.md`).
5. Ataques dos jogadores.
6. Fase dos chefes (tarefa 8.7): cada chefe vivo em `Chase` confere as fases da vida, chama ajudantes, usa a skill própria da fase, troca de alvo e lança a skill de área (ver `docs/tecnico/chefes.md`).
7. Ataques dos monstros.
8. Mortes dos monstros.

Dentro de cada fase, a ordem estável das entidades da zona.

## Atividade por setor

Monstro **ativo**: o tile dele está nos setores vizinhos (`SectorGrid.IsInRange`, a mesma regra da área de interesse, setores de 16×16) de pelo menos um jogador da zona. Monstro inativo não processa IA nem anda: fica parado onde estiver, inclusive no meio de uma volta, até um jogador chegar perto. O reaparecimento não é IA e corre mesmo sem jogador.

## Estados e transições

| Estado | O que faz | Sai para |
| --- | --- | --- |
| `Wander` (vagar) | Quando parado e a pausa venceu, dá um passo para um vizinho válido sorteado que o mantenha a no máximo `raio` + 3 tiles do ponto; fora desse raio, o passo vai em direção ao ponto. Depois sorteia a próxima pausa (2 a 5 s). O agressivo procura jogador a cada passo do ciclo. | `Chase` ao perceber (agressivo) ou ao ser golpeado (defensivo e agressivo); `Flee` ao ser golpeado (passivo). |
| `Chase` (perseguir) | Com o alvo no alcance (`Chebyshev ≤ attackRangeTiles`) e à vista, fica parado e ataca. Senão, a cada fim de passo recalcula o caminho até o tile do alvo e anda um tile. | `Return` se o alvo saiu da zona, morreu ou não tem perfil; se o monstro passou de `chaseRadiusTiles` do ponto; ou se não há caminho. |
| `Flee` (fugir, só o passivo) | A cada fim de passo, vai para o vizinho válido, a no máximo `chaseRadiusTiles` do ponto, que mais aumenta a distância de Chebyshev de quem o atacou (desempate: maior distância euclidiana ao quadrado, depois a ordem fixa das direções); se nenhum aumenta, fica parado. Nunca ataca. | `Return` quando deixa de estar em combate (5 s depois do último golpe recebido) ou o atacante saiu da zona ou morreu. |
| `Return` (voltar) | Anda pelo caminho até o tile do ponto. **Ignora ataques**: os jogadores não conseguem atacá-lo (sem dano e sem `EntityDamaged`), ele não troca de alvo e não percebe ninguém. Ao chegar: vida cheia (`Vitals.RestoreFull`), sem alvo, fora de combate. | `Wander` ao chegar ao ponto. |
| `Dead` (morto) | Fora da zona, esperando o reaparecimento. | Um monstro novo surge no ponto. |

Passo válido: um tile em 8 direções, livre, **fora de qualquer saída** (monstros não usam saídas nem trocam de zona) e, na diagonal, sem cortar quina (os dois vizinhos ortogonais também válidos), a mesma regra do jogador.

### Perceber (agressivo)

Em `Wander`, o agressivo escolhe o jogador **vivo** (com perfil de combate e vida > 0) mais próximo (Chebyshev; empate pela ordem das entidades) a no máximo `perceptionRadiusTiles` e com linha de visão (`LineOfSight`). Achou: alvo = ele, estado `Chase`.

### Ser golpeado

Quando um jogador acerta um monstro de ponto vivo (no ataque do jogador da 3.3), o monstro registra o atacante. Em `Wander`: o passivo foge dele; o defensivo e o agressivo o perseguem. Em `Chase` ou `Flee`, mantém o alvo atual. Em `Return` o golpe não acontece.

### Grupo

Quando um monstro sai de `Wander` para `Chase` ou `Flee` (golpeado ou, no agressivo, ao perceber), os outros membros vivos do **mesmo ponto** que estão em `Wander` entram no mesmo combate contra o mesmo jogador (o passivo foge dele; o defensivo e o agressivo o perseguem), mesmo que estejam inativos naquele instante (eles só se movem quando ativos). Todos entram em combate (o tempo de combate conta para a fuga).

**Tamanho de grupo** (tarefa 8.3): o monstro pode fixar nos dados quantos membros o ponto dele tem, com `minGroupSize` e `maxGroupSize` (hoje o Saqueador, 2 a 3, e o Lobo das colinas, 3 a 4). Ponto `monstro` desse monstro com `quantidade` fora da faixa é recusado na montagem da zona, e `ZoneContentTests` confere o mesmo em todo mapa de `data/zones/`. Os campos não mudam o comportamento de grupo acima; só fixam o tamanho. Provisório: ver `docs/design/2026-12-02-valores-provisorios-monstros.md`.

## Movimento

O monstro anda por tile em 8 direções, com a duração `stepDurationMs` dele no passo reto e `round(stepDurationMs × 1,4)` na diagonal (o fator da diagonal da zona). O tile novo é ocupado no início do passo, como o do jogador, e o próximo passo só começa depois que este termina. As mensagens seguem o passo do jogador: `EntityMoved` a quem vê o tile antes e depois; `EntitySpawned`/`EntityDespawned` a quem passa a ver ou deixa de ver, quando o passo muda de setor.

## Busca de caminho (`TilePathfinder`)

A* em 8 direções sobre o `ZoneGrid`, puro e determinístico:

- mesmas regras do movimento: diagonal não corta quina;
- custo 10 no passo reto e 14 na diagonal; heurística octil (`10 × max + 4 × min`), que nunca superestima;
- tile passável: livre na grade, dentro da **caixa de busca** e aceito pelo **predicado extra** (o servidor barra os tiles de saída);
- caixa de busca: só tiles a no máximo `chaseRadiusTiles + 2` (Chebyshev) do ponto do monstro; alvo fora da caixa não tem caminho;
- limite de **1024 tiles expandidos** por busca (provisório): passou disso, devolve "sem caminho";
- desempate: menor custo estimado total, depois menor heurística, depois a ordem de descoberta; os vizinhos são vistos sempre na ordem N, NE, L, SE, S, SO, O, NO;
- devolve a lista de tiles até o destino (sem o de partida) ou `null` sem caminho.

Desde a #228, a mesma classe tem o `FindPathToAreas`, usado só pela caminhada automática do cliente (ver `docs/tecnico/caminhada-automatica.md`). O miolo do A* é compartilhado, e o `FindPath` dos monstros devolve o mesmo caminho de antes.

Na perseguição, o destino é o tile do alvo; o monstro anda um tile e, no fim do passo, confere de novo alcance e visão, parando ao entrar no alcance com visão. Na volta, o destino é o tile do ponto. Sem caminho até o ponto (não deve acontecer nos mapas atuais), o monstro some (`EntityDespawned`) e reaparece no tile do ponto com vida cheia (`EntitySpawned`), mantendo o id.

## Ataque contra jogador

Regras da 3.3, de monstro contra jogador (ver `docs/tecnico/combate.md`): zona não segura; monstro vivo em `Chase`; alvo é jogador vivo com perfil; `agora ≥ próximo ataque`; Chebyshev ≤ alcance; linha de visão. O dano usa `DamageCalculator` com o `basicAttack` do monstro e a defesa do mesmo tipo do jogador e sai do `Vitals` do jogador (a mesma instância do personagem em jogo). O próximo ataque fica para `agora + attackIntervalMs`; o monstro e o jogador entram em combate. O `EntityDamaged` vai a quem vê o tile do jogador e sempre ao próprio jogador.

A zona guarda em `Zone.DamagedSessions` as sessões cujo jogador levou dano no passo; o `GameWorld` as junta e o `GameStep` marca o personagem como mudado, então o `PlayerStatus` sai no mesmo passo.

Jogador que chega a vida 0 por dano de monstro **morre** no mesmo passo (tarefa 3.5, ver `docs/tecnico/progressao.md`): a intenção de movimento vira `None`, o alvo dele é limpo, e todo monstro de ponto que o tinha de alvo em `Chase` ou `Flee` passa a `Return` sem alvo (e sem último atacante), sem se mover neste passo. Quem vê o tile recebe `EntityDied` (inclusive ele), e a sessão entra em `Zone.Deaths`. Morto não anda, não pede saída, não escolhe alvo, não ataca, não é percebido nem atacado e não regenera, até renascer.

## Skills de monstro (tarefa 8.3)

Um monstro pode ter uma lista de skills (`skills` em `data/monsters.json`), todas **skills de monstro**: skills de `data/skills.json` sem `classId` e sem mana (ver `docs/tecnico/formato-de-dados.md`). Monstro comum só lista skill de alvo `inimigo`; os alvos `area_no_chao` e `proprio` são de chefe (tarefa 8.7) e só o comportamento de chefe os usa (ver `docs/tecnico/chefes.md`). Hoje o Acólito do culto tem `marca-da-fraqueza` (debuff de −20 % nos ataques físico e mágico) e `lanca-de-cinza` (dano mágico); o Brask tem `furia-do-meio-nome` (próprio) e o Arauto Cinzento, `chuva-de-cinzas` (área).

Na fase dos ataques dos monstros, com as mesmas condições de hoje para a vez de atacar (zona não segura, monstro vivo em `Chase`, alvo jogador vivo com perfil, `agora ≥ próximo ataque`), **antes** do ataque básico o monstro percorre as skills **na ordem da lista** e usa a primeira que vale, pelas regras da tarefa 4.1 (skills que não são de alvo `inimigo` são puladas aqui):

1. recarga vencida (as recargas ficam na entidade do monstro e somem com ela na morte: o monstro reaparecido é entidade nova);
2. alvo (o jogador perseguido) a no máximo `rangeTiles` da skill (Chebyshev);
3. linha de visão até o alvo.

Usou uma skill: **ela ocupa a vez do ataque básico** (provisório): não há ataque básico neste passo e o próximo ataque fica para `agora + attackIntervalMs`. Nenhuma skill serve: o ataque básico, como antes (com alcance e visão do básico). A ordem da lista é a preferência: o Acólito abre a luta com a Marca e, enquanto ela está em recarga, usa a Lança; com as duas em recarga, o básico.

O uso reaproveita o caminho das skills do jogador (`Apply`, ver `docs/tecnico/skills.md`), sem pedido, sem validação de jogador e sem gastar mana: marca a recarga em `agora + cooldownMs`, envia `SkillUsed` a quem vê o monstro e aplica os efeitos em ordem; o monstro e o jogador entram em combate.

- **Dano em jogador:** `EntityDamaged` como no ataque básico; o jogador entra em `Zone.DamagedSessions` (o `PlayerStatus` sai no mesmo passo) e, se chega a vida 0, morre pelo mesmo `KillPlayer` do ataque básico (`EntityDied`, `Zone.Deaths`). Os efeitos seguintes da mesma skill não se aplicam (o laço para em alvo morto), e a morte limpa os efeitos do jogador.
- **Debuff em jogador:** `EffectApplied` a quem vê o jogador (e a ele); os atributos efetivos são recalculados e a sessão entra em `Zone.StatusChangedSessions`.
- Monstro em `Return` não usa skill (não está em `Chase`). Skill de monstro, usada pela IA ou pelo comportamento de chefe, tem jogador como alvo; skill de jogador só atinge jogador pelas regras de PvP da #238 (alvo único, ver `docs/tecnico/pvp.md`).
- **Área lançada por monstro** (chefe): atinge os jogadores vivos com perfil no raio e com linha de visão a partir do centro, nunca monstros; **próprio** (chefe): o efeito entra no próprio monstro (`EffectApplied`, atributos recalculados) e sai ao voltar ao ponto e na morte. Ver `docs/tecnico/chefes.md`.

## Tabela de dano e abate

Cada monstro de ponto guarda, por jogador (id da entidade), o **dano efetivo** que levou dele: o dano do golpe limitado à vida que o monstro tinha antes, na ordem do primeiro golpe de cada um. A tabela zera quando o monstro chega de volta ao ponto (`ArriveHome`) ou é teleportado a ele.

## Morte e reaparecimento

- Monstro de ponto que chega a vida 0 por ataque de jogador: depois do `EntityDamaged`, na fase das mortes do mesmo passo, o abate entra em `Zone.Kills` (`MonsterKill`) com quem recebe a experiência: o jogador com mais dano efetivo que ainda está na zona e vivo; empate, quem golpeou primeiro; ninguém serve, nenhum abate é registrado. Depois ele sai da zona e dos setores; quem o via recebe `EntityDespawned` e quem o tinha como alvo fica sem alvo (como no `Leave`).
- O reaparecimento fica marcado para `agora + respawnMs`. No primeiro passo em que o relógio chega a esse instante (nem um passo antes), um monstro novo (id novo do alocador) surge num tile sorteado do mesmo ponto, pela mesma regra do surgimento inicial, com vida cheia, vagando; quem vê o tile recebe `EntitySpawned`.

## Loot dos monstros (#239)

**Decidido por delegação, a revisar** (2026-12-04, #239): a tabela de loot mínima.

- Campo opcional `drops` em `data/monsters.json`: lista de `{ "itemId", "chancePercent", "quantity" }`, lida em `MonsterData.Drops` (`MonsterDropData`, atalho `DropList`). Validação em `docs/tecnico/formato-de-dados.md`.
- No abate, cada elegível (quem recebe e os membros do grupo dele que dividem a experiência, ver `docs/tecnico/grupo.md`), na ordem dos elegíveis, faz: missões (`OnMonsterKilled`), ouro (`EconomyRules.GoldShare`, quando ligado) e por último os `drops` (`Zone.RollMonsterDrops`, em `Zone.Loot.cs`).
- Cada item da lista tem um sorteio do `_random` da zona (o mesmo das quedas de missão): sai quando `Next(0, 100) < chance`. Com 2 ou mais elegíveis, a chance tem o bônus de loot da zona (`PartyRules.BonusedDropChance`: min(100, ⌊chance × (100 + bônus) / 100⌋)); solo, a chance dos dados. Cada sucesso entrega `quantity` unidades pelo `Zone.DeliverLoot` (inventário com auto-loot ligado; chão no tile do monstro quando não cabe ou com ele desligado; sempre um `ItemLooted`).
- Monstro sem `drops` não consome sorteio. Ajudante chamado por chefe não tem loot (sai sem abate). Chefe pode ter `drops` pelos dados, mas nenhum tem.
- Só os quatro monstros dos pontos de caça têm `drops`, com os dois tônicos que já existem; os dez de Tharn não têm. Valores em `docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md`.

## Monstros dos pontos de caça (#239)

Quatro monstros dos níveis 20 a 30, todos agressivos e de ataque físico, com os números **provisórios** de `docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md`: `cavador-morto` (20–24) e `capataz-morto` (23–27), na Pedreira Velha; `cavaleiro-morto` (26–30, bandos de 3 a 4) e `besteiro-morto` (26–30, bandos de 2 a 3, ataque de longe), na Guarnição Caída.

## Leitura para testes

- `Zone.MonsterIds`: ids dos monstros de ponto vivos, na ordem das entidades.
- `Zone.TryGetMonster(id, out MonsterInfo)`: id do monstro nos dados, nível, estado, ponto de origem, tile, alvo, vida, se está ativo e, nos ajudantes de chefe, a marca de chamado e o id do chefe.
- `Zone.GetBossHelpers` e `Zone.IsBossPhaseTriggered`: ajudantes vivos e fases disparadas de um chefe (ver `docs/tecnico/chefes.md`).
- `Zone.SpawnPoints`: os pontos resolvidos, com os membros vivos e os reaparecimentos marcados.
- `Zone.DamagedSessions` e `GameWorld.DamagedSessions`.
- `Zone.Kills`, `Zone.Deaths`, `GameWorld.Kills` e `GameWorld.Deaths` (refeitas a cada passo).

Os testes estão em `tests/Valdren.Tests/MonsterAiTests.cs`, `MonsterSkillTests.cs` (skills de monstro), `MonsterDropTests.cs` (loot dos monstros), `BossFightTests.cs` e `BossZoneTests.cs` (chefes), `MonsterSpawnTests.cs`, `ProgressionTests.cs` e `TilePathfinderTests.cs`; usam `FakeClock`, `RecordingSessionControl`, dano fixo e sorteio de comportamento fixo, sem socket.

## O que fica fora

- Saque de equipamento e de materiais, com raridade: a tabela de loot mínima da #239 só entrega itens que já existem (ver "Loot dos monstros"). A experiência dividida em grupo entrou na tarefa 7.2 (`docs/tecnico/grupo.md`).
- Ataque à distância com projétil, monstros que usam saídas.
- Skill de monstro com buff próprio ou em área e comportamento único de chefe: entraram na tarefa 8.7, só para chefe (ver `docs/tecnico/chefes.md`).
- Ameaça ("aggro") por dano nos monstros comuns: o monstro persegue quem o provocou primeiro, sem trocar pelo que bate mais (só o Arauto Cinzento troca de alvo pelo dano, ver `docs/tecnico/chefes.md`).
- Monstros das regiões seguintes (Bosque de Ysmer e adiante); os dos pontos de caça dos níveis 20 a 30 entraram na #239.
- Mostrar no cliente a IA (animações, barra de vida do monstro).
