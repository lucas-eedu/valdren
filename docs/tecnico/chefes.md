# Chefes: comportamento de Brask e do Arauto Cinzento

Data: 2026-12-02

Status: regras técnicas da tarefa 8.7 (issue #84). Aplica o item 9 do plano técnico (**decidido**): comportamento em código, ligado aos dados pelo id do monstro; números em `data/`. As mecânicas e os números são **proposta provisória, a revisar pelo Lucas**: ver `docs/design/2026-12-02-valores-provisorios-chefes.md`.

Fica por cima da IA da tarefa 3.4 (`docs/tecnico/monstros.md`) e das skills de monstro da tarefa 8.3. Sem mudança de protocolo e sem migração de banco: as mensagens usadas (`SkillUsed` de área, `EffectApplied` em monstro, `EntitySpawned`/`EntityDespawned`) já existem. O cliente não muda (aviso visual da área fica fora).

## Onde está o código

| Parte | Arquivo |
| --- | --- |
| Fase dos dados (`BossPhaseData`) e `MonsterData.Phases` | `src/Valdren.Shared/Data/BossPhaseData.cs`, `MonsterData.cs` |
| Validação de `phases` e das skills de chefe | `src/Valdren.Shared/Data/GameDataLoader.cs` |
| Estado puro da luta (`BossFight`: fases disparadas, ajudantes, recarga da área) | `src/Valdren.Server/World/Bosses/BossFight.cs` |
| Decisões puras de cada chefe (`IBossBehavior`, `BraskBehavior`, `HeraldBehavior`) | `src/Valdren.Server/World/Bosses/` |
| Registro id do monstro → comportamento (`BossBehaviors`) | `src/Valdren.Server/World/Bosses/BossBehaviors.cs` |
| Fase dos chefes no passo, ajudantes, reinício e crédito | `src/Valdren.Server/World/Zone.Bosses.cs` (parte `partial` da `Zone`) |
| Ponto de chamado sem reaparecimento (`MonsterSpawnPoint.IsSummon`) | `src/Valdren.Server/World/MonsterSpawnPoint.cs` |

## Chefe, fases e comportamento

- Todo monstro com `boss: true` ganha, ao surgir, uma luta (`BossFight`) com as fases de `phases` (ver `docs/tecnico/formato-de-dados.md`) e o comportamento registrado em `BossBehaviors` para o id dele, se houver. Hoje: `brask-o-meio-nome` → `BraskBehavior` e `arauto-cinzento` → `HeraldBehavior`.
- Chefe sem comportamento registrado usa só as fases dos dados (sem alvo por dano e sem skill de área). O chefe de teste das missões de teste não tem fases nem comportamento.
- As decisões que sorteiam usam o sorteio de comportamento da zona (o mesmo do surgimento e do vagar), injetável nos testes.

## A fase dos chefes no passo

Entre os ataques dos jogadores e os ataques dos monstros (ver a ordem do passo em `docs/tecnico/monstros.md`), cada chefe **vivo em `Chase`**, na ordem das entidades:

1. **Fases.** `BossFight.CheckPhases(vida, máxima)`: cada fase ainda não disparada nesta luta cuja condição vale (vida ≤ `hpPercent`% da máxima, em inteiros: `vida × 100 ≤ máxima × hpPercent`) dispara agora, **uma vez só** na luta. Um golpe que cruza vários limiares dispara todas, na ordem dos dados. Para cada fase disparada: os ajudantes (se a fase chama) e depois a skill própria (se a fase tem `selfSkillId`).
2. **Alvo** (comportamento): `ChooseTarget` com a tabela de dano do chefe. Brask mantém o alvo; o Arauto passa ao jogador vivo, na zona, com mais dano efetivo (empate, quem golpeou primeiro); tabela vazia mantém o alvo atual (quem ele percebeu).
3. **Skill de área** (comportamento com `UsesAreaSkill`, hoje só o Arauto): a primeira skill `area_no_chao` da lista `skills` do chefe, se a recarga venceu (ver abaixo).

## Ajudantes chamados

- Surgem `summonCount` monstros `summonMonsterId` no nível `summonLevel`, com vida cheia e as skills do monstro, cada um num tile sorteado entre os livres, fora de saída e diferentes do tile do chefe e dos outros chamados agora, a no máximo **2 tiles** (Chebyshev, `Zone.SummonRadiusTiles`) do **tile atual** do chefe; sem tile, surgem menos. Id novo; quem vê o tile recebe `EntitySpawned`.
- O ponto deles é um `MonsterSpawnPoint` de chamado (`IsSummon`), com o tile do ponto do chefe como casa, fora de `Zone.SpawnPoints`. O raio de perseguição e a caixa de busca são os do próprio ajudante, contados dessa casa.
- Entram direto em `Chase` contra o alvo atual do chefe, sem puxar o resto do ponto do chefe. Atacam pela IA comum.
- **Nunca reaparecem** e não dão experiência, queda nem progresso de missão: um Saqueador ou Morto das Granjas chamado não conta para `derrotar`, nem para a queda de item de missão.
- **Somem** (`EntityDespawned`, sem abate) quando o chefe chega ao ponto ou é teleportado a ele, quando o chefe morre e quando o próprio ajudante entraria em `Return` (perdeu o alvo, o alvo morreu, passou do raio ou não há caminho), em vez de voltar. O sumiço acontece fora dos laços sobre as entidades: o ajudante fica marcado (sem alvo, em `Return`, sem atacar nem ser atacado) e sai no fim da IA, da fase dos chefes ou das mortes do mesmo passo.
- Ajudante que morre por dano sai como monstro morto (`EntityDespawned`), mas sem `Kills`, sem missão e sem marcar reaparecimento.

## Skill própria da fase

A skill `selfSkillId` (alvo `proprio`, da lista do chefe) é aplicada no próprio chefe pelo mesmo `Apply` das skills: `SkillUsed` com o chefe de alvo, os efeitos com duração entram nele (`EffectApplied` a quem o vê) e os atributos são recalculados (no Brask, o intervalo de ataque efetivo cai de 1 600 para 1 040 ms; o próximo golpe já usa o novo). Os efeitos saem ao fim da duração, ao voltar ao ponto (`ClearEffects` do `ArriveHome`) e na morte.

## Skill de área do chefe

- Lançada **fora da vez do ataque básico**: tem relógio próprio (`BossFight.NextAreaSkillAt`) e não mexe no próximo ataque.
- A recarga é a de `skills.json` e começa na primeira vez que o chefe entra em `Chase`: a primeira sai logo no começo da luta (o relógio começa pronto) e as seguintes a cada `cooldownMs`, enquanto ele está em `Chase`.
- Centro: o tile de um jogador vivo **sorteado** (`ChooseAreaTile`) entre os que estão a no máximo `rangeTiles` do chefe (Chebyshev) e com linha de visão, na ordem das entidades. Nenhum serve: não lança e tenta no passo seguinte.
- Área lançada por monstro atinge os **jogadores vivos** com perfil a no máximo `areaRadiusTiles` do centro e com linha de visão a partir dele, na ordem das entidades; **nunca monstros** (`AreaTargets` depende de quem lança). O dano em jogador é o do `ApplyDamage`: `EntityDamaged`, a sessão entra em `Zone.DamagedSessions` e a vida 0 mata pelo `KillPlayer`. O `SkillUsed` sai com alvo 0 e o tile.
- A IA comum (`TryMonsterSkill`) pula skills que não são de alvo `inimigo`: só o comportamento de chefe usa área e próprio.

## Morte do alvo

No `KillPlayer`, todo monstro que perseguia ou fugia do morto volta ao ponto, como na 3.4, com duas exceções:

- chefe em `Chase` cujo comportamento escolhe outro alvo (`ChooseTargetAfterDeath`): o Arauto passa ao próximo de mais dano vivo na zona e segue em `Chase`; sem ninguém, volta como antes. Brask segue a 3.4 (volta).
- ajudante: some (ver acima).

## Reinício

No `ArriveHome` do chefe (e no `TeleportHome`, que o chama), além do que a 3.4 já faz (vida cheia, efeitos e tabela de dano zerados, sem alvo): `BossFight.Reset()` (todas as fases disponíveis de novo, skill de área pronta) e os ajudantes vivos somem. Numa luta nova, as fases disparam de novo.

## Crédito do `chefe`

Na morte de um chefe (`RemoveDeadMonsters`), o objetivo `chefe` é separado de `derrotar` e das quedas (ver `docs/tecnico/missoes.md`):

- avança, **uma vez por jogador**, para a união de (a) cada jogador da tabela de dano do chefe com dano > 0 que ainda está na zona (**vivo ou morto**), na ordem da tabela, e (b) os elegíveis do abate que não estão na tabela (membros do grupo de quem recebe que não bateram, ver `docs/tecnico/grupo.md`), na ordem deles. O crédito de (a) vale mesmo sem quem receba a experiência;
- logo depois do `chefe` de cada jogador do crédito, na mesma ordem, saem para ele as quedas de item de missão do chefe (a `carta-de-brask` e o `fragmento-de-metal-escuro`): **uma vez cada**, cada um com o próprio sorteio, pelos objetivos `coletar` incompletos das missões ativas dele (estado de antes do sorteio). Quem está morto, mas continua na zona, recebe como quem está vivo; quem não tem a missão ativa, ou já tem o item no máximo do objetivo, não recebe nada. **Decidido** pelo dono em 2026-12-02 (#132): quem recebe o crédito do `chefe` também recebe o item da missão;
- vem antes de `derrotar`, que segue a regra de antes: experiência, `Kills`, `derrotar` e as quedas comuns só para quem recebe e os elegíveis do grupo dele. Em chefe, os elegíveis não sorteiam de novo a queda de item de missão no `OnMonsterKilled`: ninguém a recebe duas vezes no mesmo abate;
- monstro que não é chefe: nada muda (`chefe`, `derrotar` e as quedas de item de missão saem juntos para os elegíveis, como antes).

Assim, nas missões `o-meio-nome` e `o-arauto-cinzento` (o `chefe` vem antes do `coletar` da queda do próprio chefe), quem bateu sem receber o abate completa o `chefe` e o `coletar` na mesma morte.

## Brask, o Meio-Nome

- Fase única dos dados: a 50 %, 2 Saqueadores nível 5 e a Fúria do Meio-Nome nele mesmo.
- Perseguição curta pelos dados (`chaseRadiusTiles` 8): a caixa de busca (8 + 2 = 10 em volta de (80, 42)) vai de (70, 32) a (90, 52), dentro do chão do acampamento do Vau, de (65, 29) a (95, 55).
- Alvo e reação à morte do alvo: as regras da 3.4.

## O Arauto Cinzento

- Fases dos dados: a 66 % e a 33 %, 2 Mortos das Granjas nível 8 em cada.
- Alvo por dano e troca de alvo na morte (acima).
- Chuva de Cinzas (`chuva-de-cinzas`): a cada 8 s, no tile de um jogador sorteado a até 6 tiles e à vista.
- Reaparece no tempo dos dados (`respawnMs` 300 000).

## Leitura para testes

- `Zone.GetBossHelpers(id)`: ids dos ajudantes vivos do chefe, na ordem do chamado.
- `Zone.IsBossPhaseTriggered(id, índice)`: se a fase (na ordem dos dados) já disparou na luta atual.
- `Zone.TryGetMonster(id, out MonsterInfo)`: `IsSummon` e `SummonerId` nos ajudantes.

Os testes estão em `tests/Valdren.Tests/BossFightTests.cs` (estado e decisões puras) e `BossZoneTests.cs` (os chefes reais na zona), além de `GameDataLoaderTests.cs` (fases), `SkillDataLoaderTests.cs`, `MonsterSkillTests.cs` e `QuestTests.cs` (crédito). O crédito com a queda de item de missão (#132) está em `BossZoneTests`: `Brask_Death_CreditsTheBossAndTheLetterToEveryoneWhoHitHim_TheKillOnlyToTheRecipient`, `Brask_Death_PlayerWithoutTheQuest_GetsNoLetter`, `Brask_Death_PlayerWithTheLetterAlreadyAtTheMaximum_GetsNoOther` e `Brask_Death_EveryoneInTheDamageTableDead_AllGetTheBossAndTheLetter_WithoutKills`. Os testes usam `FakeClock`, `RecordingSessionControl`, dano fixo e sorteio de comportamento fixo, sem socket. Os percursos `MainQuestsAct2Tests` e `MainQuestsAct3Tests` jogam os atos com o comportamento novo.

## O que fica fora

- Aviso visual da área no cliente (marcação do chão antes da chuva).
- Ameaça por dano nos monstros comuns e no Brask.
- Chefes de outras regiões.
