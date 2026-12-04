# Progressão: experiência, nível, morte e renascimento

Data: 2026-12-02

Status: regras técnicas da tarefa 3.5 (issue #55), que fecha o ciclo do marco 3 no servidor. Aplica o que está **decidido** em `docs/design/2026-11-30-base-do-jogo.md` (níveis 1–30; experiência principalmente de missões e um pouco dos monstros; morrer perde parte da experiência do nível atual, sem perder itens, e renasce na cidade da região) e o item 9 do plano técnico (data-driven). Os números são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-progressao.md`.

## Onde está o código

| Parte | Arquivo |
| --- | --- |
| Curva de níveis (`LevelData`) e carga (`GameDataLoader.LevelsSpec`) | `src/Valdren.Shared/Data/LevelData.cs`, `GameDataLoader.cs`, `GameData.cs` |
| Contas puras (`ExperienceRules`: redução, ganho, perda) | `src/Valdren.Shared/Progression/ExperienceRules.cs` |
| Mensagens novas e versão do protocolo | `src/Valdren.Shared/Messages/Messages.cs`, `src/Valdren.Shared/Protocol.cs` |
| Tabela de dano, abate e morte do jogador | `src/Valdren.Server/World/Zone.Monsters.cs`, `MonsterKill.cs` |
| Jogador morto, ponto de renascimento, subida na zona | `src/Valdren.Server/World/Zone.cs` |
| Abates e mortes do mundo, renascimento | `src/Valdren.Server/World/World.cs` |
| Aplicação do ganho, perda, salvamentos e mensagens ao jogador | `src/Valdren.Server/GameStep.cs` |
| Nível, experiência e atributos alteráveis do personagem em jogo | `src/Valdren.Server/Characters/OnlineCharacters.cs` |

As contas ficam na biblioteca compartilhada, sem relógio, rede nem banco, para o cliente poder usar as mesmas regras.

## Representação da experiência

A experiência é sempre a de **dentro do nível atual**, de 0 até `experienceToNext(nível) − 1` (`data/levels.json`, ver `docs/tecnico/formato-de-dados.md`). No nível 30 fica 0. Vale para o `OnlineCharacter`, o `PlayerStatus`, a cópia de salvamento e a coluna `Characters.Experience`. **Sem migração nova**: as colunas `Level`, `Experience`, `CurrentHp` e `CurrentMp` já existiam (a última migração continua `20261202150000_AddCharacterVitals`), e os personagens existentes estão no nível 1 com experiência 0.

Com a curva vazia (`GameData` montado à mão nos testes, sem o parâmetro `levels`), a experiência nunca muda: sem ganho nem perda. O carregador sempre exige `levels.json`.

## Quem recebe a experiência

- Cada monstro de ponto guarda, por jogador (id da entidade), o **dano efetivo** que levou dele: o dano do golpe limitado à vida que o monstro tinha antes do golpe, na ordem do primeiro golpe de cada jogador. A tabela zera quando o monstro chega de volta ao ponto (`ArriveHome`) ou é teleportado a ele (`TeleportHome`, que termina no `ArriveHome`).
- Quando o monstro morre (fase 6 do passo da zona), recebe a experiência o jogador com **mais dano** que ainda está na zona e **vivo**; empate, quem golpeou **primeiro**. Se ninguém serve, ninguém recebe. Jogador morto não recebe, nem no mesmo passo em que morreu (a fase 5, dos ataques dos monstros, vem antes da fase 6).
- O abate entra em `Zone.Kills` como `MonsterKill` (sessão e id da entidade de quem recebe, id da entidade do monstro, id do monstro nos dados, nível do monstro e a experiência base `MonsterData.ExperienceAt(nível)`). O `GameWorld` junta os abates das zonas em `GameWorld.Kills`.
- **Em grupo (7.2):** depois de escolher quem recebe (a regra acima não muda), a zona junta os **elegíveis**: quem recebe, sempre primeiro, e os outros membros do grupo dele, na ordem do grupo, que estão na mesma zona, vivos e a até 30 tiles (Chebyshev) do tile do monstro na morte. Com `n` elegíveis, cada um ganha um `MonsterKill` próprio com a parte `⌊⌊base × (100 + 10 × (n − 1)) / 100⌋ / n⌋` (mínimo 1 com base > 0) e o campo `PartySize = n`; com `n = 1` (sem grupo) a base fica igual à de antes. A redução por nível (abaixo) continua individual: o `GameStep` aplica a de cada membro sobre a parte dele e envia o `ExperienceGained` a cada um. Membro no nível 30 conta na divisão, mas não ganha. Regras completas em `docs/tecnico/grupo.md`; valores **provisórios** em `docs/design/2026-12-02-valores-provisorios-grupo.md`.

## Redução por nível

`diferença = nível do jogador − nível do monstro`. Até 2 (inclusive monstro acima): 100 %; 3: 75 %; 4: 50 %; 5: 25 %; 6 ou mais: 10 % (`ExperienceRules.ReductionPercent`, **PROVISÓRIO**). O resultado é arredondado para baixo, com mínimo 1 quando a experiência base e a porcentagem são maiores que 0 (`ExperienceRules.KillExperience`). Monstro acima do jogador dá 100 %, sem bônus.

## Ganho e subida de nível

`ExperienceRules.ApplyGain(dados, nível, experiência, quantia)`:

- no nível 30 o ganho é ignorado: a experiência fica 0 e nenhuma mensagem de ganho sai;
- abaixo disso, soma e, enquanto `experiência ≥ experienceToNext(nível)` e nível < 30, desconta e sobe um nível (vários de uma vez, com a sobra);
- ao chegar no 30, a experiência vira 0.

No `GameStep`, para cada abate do passo:

1. o próprio jogador recebe `ExperienceGained(quantia, id do monstro)`;
2. se subiu: atributos recalculados por `StatCalculator.Compute(classe, nível novo)`; o `Vitals` compartilhado recebe `SetMax` com as máximas novas e `RestoreFull` (vida e mana cheias); a entidade da zona passa a ter o nível e os atributos novos (`GameWorld.SetPlayerProgress` → `Zone.SetPlayerProgress`), e quem vê o tile do jogador recebe `EntityLevelUp(id, nível)` (inclusive ele); quem passa a vê-lo depois recebe o `EntitySpawned` com o nível novo; a subida **salva**;
3. o `PlayerStatus` sai no fim do passo.

A parte comum (marcar o `PlayerStatus` e, se subiu, atributos, vida e mana cheias e `EntityLevelUp`) fica em `GameStep.ApplyGainedExperience`, usada pelo abate e pela recompensa de missão; o abate continua salvando na subida.

## Experiência de missão (6.3)

A recompensa de missão entregue (campo `rewards.experience` de `data/quests.json`) passa pela mesma regra: `ExperienceRules.ApplyGain`, **sem redução por nível** (a redução é só do abate de monstro; a missão já tem nível mínimo), podendo subir vários níveis de uma vez, com a mesma subida do abate (atributos com os bônus do equipamento, vida e mana cheias, `EntityLevelUp` a quem vê). O `GameStep` a aplica logo depois do `ChooseDialogOption` que entregou a missão; não envia `ExperienceGained` (o aviso é o `QuestRewarded`, com a experiência efetivamente ganha) e não salva à parte: a cópia da entrega sai depois do passo do mundo, com nível, experiência, inventário e missões juntos. No nível 30 a experiência é ignorada e o aviso traz 0. Regras completas em `docs/tecnico/missoes.md`.

## Morte do jogador

Detectada quando o dano de monstro (fase 5, `TryMonsterAttack`) leva a vida do jogador a 0. Desde a #238, também o golpe de outro jogador (ataque básico ou skill de alvo único, pelas regras de PvP de `docs/tecnico/pvp.md`): a morte é a mesma, e o matador pode ganhar karma. No mesmo passo:

- a intenção de movimento vira `None` e o alvo do jogador é limpo;
- todo monstro de ponto com esse jogador de alvo, em `Chase` ou `Flee`, passa a `Return` sem alvo (e sem último atacante), sem se mover neste passo;
- quem vê o tile recebe `EntityDied(id)` (inclusive o próprio jogador), depois do `EntityDamaged`;
- a sessão entra em `Zone.Deaths` (juntadas em `GameWorld.Deaths`).

Jogador morto não anda (`SetIntent` é ignorado), não pede troca de zona, não ataca, não escolhe alvo (`SetTarget` é ignorado), não é percebido nem atacado e **não regenera** (o pulso do `GameStep` pula vida 0). Quem passa a ver um jogador morto depois (entrada, passo que muda de setor, chegada por troca de zona) recebe o `EntitySpawned` dele seguido do `EntityDied`.

**Perda:** `perda = floor(experienceToNext(nível) × deathLossPercent(nível) / 100)`, limitada à experiência atual (nunca negativa, nunca cai de nível; nenhum item é perdido). No nível 30 a perda é 0. O jogador recebe `ExperienceLost(perda)` (mesmo com 0) e o `PlayerStatus` no fim do passo. A morte **salva** (vida 0 e a experiência nova).

**Exceção do karma (#238, decidido por delegação, a revisar):** quem morre com karma maior que 0, por monstro ou por jogador, perde o **dobro** da porcentagem (`ExperienceRules.DeathLoss` com multiplicador 200, com o mesmo limite) e tem 25% de chance de derrubar um item no chão, sem dono (nunca item de missão nem o `ouro`). É a única exceção à regra "a morte não perde itens". Sem karma, a perda é a normal, inclusive na morte em PvP. Regras em `docs/tecnico/pvp.md`.

## Renascimento

- Mensagem do cliente `RespawnRequest` (tag 9). Só vale para jogador em jogo e morto; vivo, é ignorada sem resposta.
- Destino: a zona inicial do mundo (`GameWorld.StartZone`, hoje `vila-de-tharn`), no primeiro ponto `renascimento` dela (`Zone.TryGetRespawn`, lido em `Zone.FromMap`); sem esse ponto, o ponto `entrada` (os mapas de teste não têm `renascimento`). Ver `GameWorld.RespawnPoint`.
- `GameWorld.Respawn` executa como a troca de zona: vida e mana cheias (`Vitals.RestoreFull` na instância compartilhada), `Leave` na zona atual (`EntityDespawned` a quem o via) e `Arrive` no destino com o mesmo id de entidade (`ZoneChange` para o próprio jogador e `EntitySpawned` para quem vê), fora de combate e sem alvo. Vale também quando o destino é a zona atual.
- O `GameStep` marca o `PlayerStatus` e **salva**.

## Entrar com vida 0

Quem desconectou morto entra direto no ponto de renascimento, com vida e mana cheias, sem nova perda (a perda já foi aplicada e salva na morte).

## Ordem no passo

Na zona: movimento dos jogadores (morto não anda nem pede saída), reaparecimentos, IA dos monstros, ataques dos jogadores (tabela de dano), ataques dos monstros (mortes de jogadores) e mortes dos monstros (abates).

No `GameStep`, depois de `GameWorld.Step()`: dano de monstro (marca o `PlayerStatus`), abates (queda do karma, experiência e subida), mortes (perda, queda de item com karma e salvamento), karma dos matadores de jogador (`KarmaChanged` e salvamento), trocas de zona (salvamento), regeneração (pula mortos), salvamento periódico e o `PlayerStatus` de quem mudou. O `RespawnRequest` é tratado com os outros comandos, antes do passo do mundo.

## Mensagens

`Protocol.Version` subiu de 7 para **8**. As tags 0–8 e 100–110 não mudaram.

| Mensagem | Tag | Direção | Quem recebe |
| --- | --- | --- | --- |
| `RespawnRequest` | 9 | cliente → servidor | — |
| `ExperienceGained(long Amount, int SourceEntityId)` | 111 | servidor → cliente | só o jogador que ganhou |
| `EntityLevelUp(int EntityId, int Level)` | 112 | servidor → cliente | área de interesse, inclusive ele |
| `EntityDied(int EntityId)` | 113 | servidor → cliente | área de interesse, inclusive ele |
| `ExperienceLost(long Amount)` | 114 | servidor → cliente | só quem morreu |

O `PlayerStatus` não muda de formato: o campo `Experience` é a experiência dentro do nível. O `HandshakeGate` já deixa passar mensagens de jogo dentro do jogo, sem mudança.

## Salvamentos

Além dos gatilhos de `docs/tecnico/personagens.md` (desconexão, troca de zona, a cada minuto, parada limpa): subida de nível, morte e renascimento. Todos pela cópia imutável entregue ao `CharacterSaver`, nunca chamando o banco no ciclo.

## Testes

- `tests/Valdren.Tests/ExperienceRulesTests.cs`: contas puras (redução por diferença de nível, mínimo 1, subir um e vários níveis, teto no 30, perda sem ficar negativa e sem cair de nível, perda 0 no 30, curva vazia não muda nada).
- `tests/Valdren.Tests/ProgressionTests.cs`: zona e `GameStep` sem rede (abate para quem causou mais dano, empate para quem golpeou primeiro, quem saiu da zona ou morreu não recebe, morte, monstros que largam o alvo morto, morto não anda nem regenera, `EntityDied`, subida com `EntityLevelUp`, renascimento, entrada com vida 0, salvamentos e mensagens).
- `GameDataLoaderTests` e `GameDataContentTests`: carga e recusas de `data/levels.json` e a curva real.

## O que fica fora

- A parte do cliente (experiência, nível, tela de morte e botão de renascer, tarefa 3.6) está em `docs/tecnico/interface-de-combate.md`.
- Experiência de recompensa de missão em grupo: a entrega continua individual (cada um entrega a própria missão); só o abate é dividido (7.2, `docs/tecnico/grupo.md`).
- Saque e perda de itens (a morte não perde itens, **decidido**; exceção: a morte com karma, ver `docs/tecnico/pvp.md`).
- Ponto de renascimento por região (entra com a segunda região).
