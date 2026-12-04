# Combate: alvo e ataque básico

Data: 2026-12-02

Status: regras técnicas da tarefa 3.3 (issue #53). Aplica o que está **decidido**: combate por alvo selecionado, com o servidor validando alcance e linha de visão (`docs/design/2026-11-30-base-do-jogo.md`); Vila de Tharn como zona segura (`docs/design/2026-12-01-regiao-campos-de-tharn.md`); sem PvP na base (desde a #238, PvP a partir do nível 20 fora da zona segura, decidido por delegação, a revisar: `docs/tecnico/pvp.md`); servidor decide tudo e as regras ficam testáveis sem rede (plano técnico). Os números são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-combate.md`.

Os monstros de ponto (surgimento, IA, ataque contra jogadores, morte e reaparecimento) entraram com a tarefa 3.4: as regras deles estão em `docs/tecnico/monstros.md`, e aqui ficam só os pontos em que mudam o combate. A experiência do abate e a morte do jogador entraram com a 3.5 (`docs/tecnico/progressao.md`). A forma de pôr na zona uma criatura parada, sem IA (`Zone.AddCreature`), continua igual, para os testes e, depois, para os NPCs.

## Onde está o código

| Parte | Arquivo |
| --- | --- |
| Tipo do ataque (`AttackType`) | `src/Valdren.Shared/Combat/AttackType.cs` |
| Sorteio injetável (`ICombatRandom`, `SystemCombatRandom`) | `src/Valdren.Shared/Combat/ICombatRandom.cs` |
| Fórmula do dano (`DamageCalculator`) | `src/Valdren.Shared/Combat/DamageCalculator.cs` |
| Linha de visão (`LineOfSight`) | `src/Valdren.Shared/World/LineOfSight.cs` |
| Distância de Chebyshev (`TileDistance`) | `src/Valdren.Shared/World/TileDistance.cs` |
| Vida e dano (`Vitals.TakeDamage`, `Vitals.IsDead`) | `src/Valdren.Shared/Stats/Vitals.cs` |
| Alvo, ataque e estado em combate | `src/Valdren.Server/World/Zone.cs` |
| Perfil de combate do jogador (`PlayerCombatant`) | `src/Valdren.Server/World/PlayerCombatant.cs` |
| Monstros de ponto: IA, ataque contra jogador, morte e reaparecimento | `src/Valdren.Server/World/Zone.Monsters.cs` (ver `docs/tecnico/monstros.md`) |

As classes da biblioteca compartilhada são puras (sem rede nem relógio), para o cliente poder usar as mesmas regras.

## Entidades

Toda entidade da zona tem tipo (`EntityKind`: `Player`, `Monster`, `Npc`) e nível, que vão no `EntitySpawned`.

- **Jogador**: ligado a uma sessão. Entra com um `PlayerCombatant` (nível, atributos calculados, vida e mana e o tipo do ataque básico da classe). O `Vitals` é a **mesma instância** do personagem em jogo, para a zona e o personagem verem a mesma vida. Sem perfil (uso dos testes antigos), entra com nível 1, pode ser escolhido como alvo e não ataca.
- **Monstro de ponto**: criado pela zona a partir dos pontos `monstro` do mapa, com os números de `data/monsters.json` no nível do ponto. Não tem sessão (nunca recebe mensagem), anda pela IA, ataca jogadores, morre e reaparece; nunca pisa em saída (ver `docs/tecnico/monstros.md`).
- **Criatura** (monstro ou NPC sem IA): posta por `Zone.AddCreature(tipo, nome, nível, x, y, atributos, vida?)` num tile livre, parada. Não tem sessão: nunca recebe mensagem, não anda, não pisa em saída, não ataca e, com vida 0, fica na zona morta, sem sumir nem reaparecer (como na 3.3).
- **NPC de ponto**: criado pela zona a partir dos pontos `npc` do mapa (tarefa 6.1), com tipo `Npc`, nível 1 e sem perfil de combate. Parado, sem IA; nunca recebe dano, nem de ataque básico nem de skill, mesmo em zona não segura. O diálogo está em `docs/tecnico/npcs-e-dialogos.md`.

## Escolha de alvo

- O cliente envia `SelectTarget(entityId)` (tag 7) e `ClearTarget` (tag 8); o `GameStep` repassa ao mundo e o mundo à zona da sessão.
- Escolher só vale para entidade **da mesma zona**, **visível** à sessão (setor do jogador e os 8 vizinhos, a mesma área de interesse das mensagens) e **diferente da própria**. O resto (id inexistente, de outra zona, fora da área de interesse, o próprio jogador) é ignorado sem exceção e sem mudar o alvo atual.
- NPC pode ser escolhido, mas **nunca recebe dano**. Jogador pode ser escolhido e só apanha pelas regras de PvP de `docs/tecnico/pvp.md` (#238): fora da zona segura, a partir do nível 20, fora do mesmo grupo, e só se estiver marcado ou com karma, ou se foi escolhido de propósito pelo `ForceAttack` (o item "Atacar" do menu). O `SelectTarget` tira o forçado.
- Quando a entidade escolhida sai da zona (desconexão ou troca de zona), o alvo de quem a tinha é limpo. O alvo do próprio jogador também se perde ao trocar de zona.

## Ataque básico

A cada passo do ciclo, **depois do movimento**, na ordem estável das entidades da zona, cada jogador com alvo e perfil de combate ataca se **tudo** vale:

1. a zona não é segura;
2. o atacante está vivo;
3. o alvo é um monstro vivo e, se for monstro de ponto, não está voltando ao ponto (voltando, ele ignora ataques: nenhum dano e nenhuma mensagem), **ou** um jogador que pode ser batido pelas regras de PvP (`docs/tecnico/pvp.md`; o golpe aplica a marcação e, com a vida em 0, o atacante é o matador);
4. o intervalo passou (`agora ≥ próximo ataque`);
5. o alvo está no alcance: distância de Chebyshev (`max(|dx|, |dy|)`) ≤ `AttackRangeTiles` da classe;
6. há linha de visão entre os tiles do atacante e do alvo.

Fora do alcance ou sem visão nada acontece, e o jogador **não anda sozinho** até o alvo. Atacar andando é permitido.

**Todas as classes atacam à distância** (decidido pelo Lucas em 2026-12-03, #229): toda classe tem `AttackRangeTiles` ≥ 2 (DK 3, Healer 4, Mago 5, Arqueiro 6, provisórios) e toda skill de classe com dano tem alcance ≥ 2. A validação é a mesma para todas as classes (Chebyshev e `LineOfSight`), sem regra por classe; um teste de conteúdo garante o mínimo de 2 tiles.

Ao atacar: calcula o dano, tira da vida do alvo, marca o próximo ataque em `agora + AttackIntervalMs`, marca o último combate do atacante e do alvo e envia `EntityDamaged`.

- **Ritmo**: o primeiro ataque sai assim que as condições valem (no mesmo passo em que o alvo é escolhido, se já estiver no alcance). Depois, a cada `AttackIntervalMs` da classe (DK: ataques em 0, 1500 e 3000 ms). Trocar ou limpar o alvo **não** zera o ritmo: escolher de novo não acelera.
- **Alvo morto**: o monstro de ponto com vida 0 sai da zona no fim do mesmo passo, depois do `EntityDamaged`: quem o via recebe `EntityDespawned` e quem o tinha como alvo fica **sem alvo** (como quando uma entidade sai da zona); ele reaparece depois de `respawnMs` (ver `docs/tecnico/monstros.md`). A criatura de `AddCreature` com vida 0 fica morta na zona e deixa de ser atacada; o alvo continua escolhido. A experiência do abate vai a quem causou mais dano ao monstro de ponto (ver `docs/tecnico/progressao.md`).
- **Reação**: o monstro de ponto golpeado reage conforme o comportamento (o passivo foge, o defensivo e o agressivo perseguem quem bateu) e o grupo do mesmo ponto entra junto (ver `docs/tecnico/monstros.md`).

## Ataque dos monstros

Na fase dos ataques do passo, **depois** dos ataques dos jogadores, cada monstro de ponto ataca o jogador que persegue se **tudo** vale: zona não segura; o monstro está vivo e perseguindo; o alvo é um jogador vivo com perfil de combate; o intervalo do monstro passou; o alvo está no alcance do monstro (Chebyshev) e há linha de visão. O dano usa o mesmo `DamageCalculator`, com o `basicAttack` do monstro e a defesa do mesmo tipo do jogador, e sai do `Vitals` do jogador, que é a mesma instância do personagem em jogo. O monstro e o jogador entram em combate (regeneração a um quarto e saídas bloqueadas, regras atuais). O `EntityDamaged` vai a toda sessão que vê o tile do jogador e sempre ao próprio jogador.

A zona expõe em `Zone.DamagedSessions` as sessões cujo jogador levou dano no passo (lista refeita a cada passo); o `GameWorld` as junta em `GameWorld.DamagedSessions` e o `GameStep` marca o personagem como mudado, então o `PlayerStatus` com a vida nova sai **no mesmo passo**. Jogador que chega a vida 0 **morre** no mesmo passo: para de agir, os monstros o esquecem, quem o vê recebe `EntityDied` e ele não regenera até renascer (regras em `docs/tecnico/progressao.md`).

## Dano

`DamageCalculator.Compute(tipo, atacante, alvo, sorteio)`, só com inteiros:

- base = ataque do tipo do atacante − defesa do mesmo tipo do alvo (físico contra defesa física, mágico contra defesa mágica);
- sorteia `r` inteiro em [0, 20] (`Next(0, 21)`);
- dano = `(base × (90 + r) + 50) / 100`: ±10 %, arredondado para o mais próximo;
- mínimo 1, aplicado depois da variação (base ≤ 0 dá 1).

`MinDamage` e `MaxDamage` devolvem os extremos (r = 0 e r = 20). O sorteio vem de `ICombatRandom`: a zona usa um `SystemCombatRandom` próprio (só na thread do ciclo) e os testes passam um gerador fixo.

## Linha de visão

`LineOfSight.HasLineOfSight(grade, x1, y1, x2, y2)`:

- linha de Bresenham entre os centros dos tiles;
- os tiles de **origem e destino não são conferidos**;
- **mesmo tile** sempre tem linha de visão;
- cada **tile intermediário bloqueado** (inclusive fora da grade) corta a visão;
- **canto raspado**: num passo diagonal da linha (x e y mudam juntos), a visão é cortada só se os **dois** vizinhos ortogonais daquele passo estiverem bloqueados. Uma parede de um lado só não corta; duas paredes encostadas pela quina cortam;
- **simetria**: a linha é sempre traçada do ponto de menor (y, x) para o de maior, então A vê B se e só se B vê A.

## Zona segura

A propriedade de mapa `segura` (`bool` no Tiled; ver `docs/tecnico/formato-de-zona.md`) vira `ZoneMap.IsSafe` e `Zone.IsSafe`. Em zona segura escolher alvo continua permitido, mas **nenhum ataque acontece**. Hoje só a Vila de Tharn é segura.

## Estado "em combate"

- Em combate = houve ataque dado ou recebido há menos de `ZoneOptions.CombatTimeoutMs` (5000 ms, **provisório**). O atacante e o alvo entram em combate a cada ataque.
- Em combate, terminar um passo numa saída **não** troca de zona, e a regeneração de vida e mana cai para um quarto (`GameStep.RegenPulse`, tarefa 3.2).
- A troca de zona leva adiante o perfil de combate e o instante do último combate.
- `Zone.SetInCombat(sessão, true)` (só dos testes) marca o último combate agora; `false` limpa.

## Mensagens (protocolo versão 7)

| Mensagem | Tag | Sentido | Conteúdo |
| --- | --- | --- | --- |
| `SelectTarget` | 7 | cliente → servidor | id da entidade escolhida |
| `ClearTarget` | 8 | cliente → servidor | nada |
| `EntityDamaged` | 110 | servidor → cliente | id do atacante, id do alvo, dano e vida do alvo em milésimos |
| `EntitySpawned` | 102 | servidor → cliente | ganhou `Kind` (tipo) e `Level` (nível) no fim, com padrão jogador e nível 1 |

- `EntityDamaged` vai a toda sessão que vê o tile do alvo e **sempre** ao atacante e ao alvo, quando são jogadores. Sessões fora da área de interesse não recebem; monstros e criaturas nunca recebem.
- Os monstros de ponto não mudaram o protocolo: usam `EntitySpawned` (com `Kind = Monster` e o nível do ponto), `EntityMoved`, `EntityDespawned`, `EntityDamaged` e `PlayerStatus`.
- `TargetHpPermille` é a vida do alvo depois do dano em milésimos da vida máxima (0 a 1000), arredondada **para cima** enquanto houver vida: só a vida 0 dá 0, para o cliente nunca mostrar alvo vivo com barra vazia.
- As tags 0 a 6 e 100 a 109 não mudaram.

## Efeito do golpe no cliente

Desde a #229, cada dano de jogador mostra no cliente um golpe que viaja do atacante até o alvo. É só visual: o protocolo não mudou, o servidor não sabe do projétil e o número de dano e a reação aparecem na hora, sem esperar a chegada. As regras são puras, na biblioteca compartilhada, e cobertas por testes (`ProjectileRulesTests`, `ProjectileSelectorTests`). Valores **provisórios**, decididos por delegação, a revisar: `docs/design/2026-12-04-valores-provisorios-combate-a-distancia.md`.

| Parte | Arquivo |
| --- | --- |
| Tipos (`ProjectileKind`: `Slash`, `Pierce`, `Impact`, `Magic`) | `src/Valdren.Shared/Combat/ProjectileKind.cs` |
| Tipo por arma e por skill, viagem e cores (`ProjectileRules`) | `src/Valdren.Shared/Combat/ProjectileRules.cs` |
| Escolha do projétil de cada dano (`ProjectileSelector`) | `src/Valdren.Shared/Combat/ProjectileSelector.cs` |
| Desenho e movimento (`ProjectileEffect`) | `client/ProjectileEffect.cs` |

`ProjectileRules`:

- **Ataque básico, pela arma** (como em `AttackAnimations`, o cliente não sabe a classe dos outros): espada dá corte; lança e arco, perfuração; maça, impacto; cajado ou cetro, magia; sem arma, impacto. Na base: DK corte, Arqueiro perfuração, Mago e Healer magia.
- **Skill**: se o primeiro efeito de dano é mágico, ou se não há efeito de dano (só debuff), magia; se é físico, o tipo da arma do lançador, com cajado virando impacto; lançador sem arma (monstro), impacto.
- **Viagem**: `TravelMs(distância em pixels)` a 600 px/s, entre 60 e 350 ms.

`ProjectileSelector`:

- `NoteSkill(lançador, tipo, agora)` no `SkillUsed`; um `EntityDamaged` do mesmo atacante até 250 ms depois usa o tipo da skill (todos os alvos da mesma skill de área), senão o do ataque básico.
- Todo dano de jogador em outro alvo tem projétil, mesmo encostado; dano de monstro, só a 2 tiles ou mais (perto, fica o avanço do círculo); atacante igual ao alvo, nenhum.
- A anotação é esquecida quando a entidade sai da vista e na troca de zona.

## O que fica fora

- Nada do combate é gravado no banco: a vida do jogador já é salva desde a 3.2 (o karma do PvP é gravado, ver `docs/tecnico/pvp.md`).
- Saque do monstro (itens). A experiência e a morte do jogador estão em `docs/tecnico/progressao.md`.
- A parte do cliente (alvo, barras de vida e números de dano) está em `docs/tecnico/interface-de-combate.md`.
- Crítico.

## Skills

As skills (tarefa 4.1) usam a mesma base deste documento: alvo só na área de interesse, alcance de Chebyshev, a mesma `LineOfSight`, a mesma defesa, variação ±10 % e dano mínimo 1, `EntityDamaged` com o mesmo envio, a tabela de dano do monstro e o estado em combate. Os atributos usados no combate (ataque básico, dano recebido, intervalo e alcance) passam a ser os **efetivos**: base mais os efeitos de `buff`/`debuff` ativos. As regras próprias (ordem de validação, efeitos, área, renovação, morte, troca de zona e as mensagens da versão 9) estão em `docs/tecnico/skills.md`.
