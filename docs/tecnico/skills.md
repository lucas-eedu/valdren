# Skills no servidor

Data: 2026-12-02

Status: regras técnicas da tarefa 4.1 (issue #57). Aplica o que está **decidido** em `docs/design/2026-11-30-base-do-jogo.md` (5 skills por classe nos níveis 1, 5, 10, 15 e 20; área lançada num ponto do chão; o servidor valida alcance, recarga, custo de mana e linha de visão), o item 9 do plano técnico (dados em `data/`, comportamento em código) e as regras da issue (sem PvP, zona segura, estado em combate). Os números e as fórmulas são **provisórios**: ver `docs/design/2026-12-02-valores-provisorios-skills.md`. O formato de `data/skills.json` está em `docs/tecnico/formato-de-dados.md`.

`data/skills.json` tem as 12 skills da tarefa 4.2 (níveis 1, 5 e 10 das quatro classes; desde a #230, o Lampejo do Cetro do Healer é do nível 1; valores em `docs/design/2026-12-02-valores-provisorios-skills.md` e `docs/design/2026-12-04-valores-provisorios-skill-inicial.md`) e, desde a tarefa 8.3, 2 **skills de monstro** (sem `classId`), do Acólito do culto; elas nunca são liberadas nem ensinadas a jogador (ver "Monstro como lançador" abaixo). Os testes de comportamento continuam usando as skills de teste de `tests/Valdren.Tests/GameData/skills-de-teste/skills.json`, que o `TestSkills` põe no lugar das reais. Os mestres de classe, as skills aprendidas e a barra no cliente são da tarefa 4.3: ver `docs/tecnico/mestres-e-barra-de-skills.md`.

## Onde está o código

- `src/Valdren.Shared/Data/SkillData.cs`: `SkillData`, `SkillEffectData` e os enums do formato; `SkillData.IsOffensive` (alvo `inimigo` ou `area_no_chao`) e `SkillData.Fits` (efeito × alvo).
- `src/Valdren.Shared/Data/GameData.cs`: `Skills`, `TryGetSkill`, `UnlockedSkills(classe, nível)`, `GameData.IsUnlocked` e `InBarOrder` (ordem da barra).
- `src/Valdren.Shared/Stats/StatModifier.cs`: modificador de atributo (valor ou porcentagem), atributos efetivos e duração efetiva do passo.
- `src/Valdren.Shared/Stats/StatCalculator.cs`: `WithModifiers`, os pisos dos atributos, usados também pelos efeitos.
- `src/Valdren.Shared/Combat/SkillFormulas.cs`: dano e cura de skill.
- `src/Valdren.Shared/Stats/Vitals.cs`: `TrySpendMp` e `Heal`.
- `src/Valdren.Server/World/Zone.Skills.cs`: fila de pedidos, validação, efeitos, recargas e as leituras para os testes (`TryGetStats`, `GetEffects`, `GetCooldownEnd`).
- `src/Valdren.Server/GameStep.cs`: recebe `UseSkill` e `UseSkillAtPoint`, resolve o id em `GameData` e copia os atributos efetivos para o personagem em jogo.

## Quem conhece a skill

Desde a 4.3, o personagem conhece só as skills que **aprendeu** com o mestre da própria classe (ver `docs/tecnico/mestres-e-barra-de-skills.md`). Para usar, a skill precisa estar aprendida **e** liberada: da classe do personagem e com `requiredLevel` até o nível dele (`GameData.IsUnlocked`; a lista é `GameData.UnlockedSkills`). A classe e as aprendidas chegam à zona no perfil de combate (`PlayerCombatant.ClassId` e `PlayerCombatant.LearnedSkills`); jogador sem classe ou sem nenhuma aprendida não conhece nenhuma. Desde a #230, todo personagem novo nasce com a skill inicial da classe aprendida, e o antigo a recebe ao entrar (ver `docs/tecnico/mestres-e-barra-de-skills.md`); a validação de uso não mudou.

## Pedido e fase das skills

- O cliente manda `UseSkill` (skill e entidade alvo; o alvo é ignorado em `proprio`) ou `UseSkillAtPoint` (skill e tile do chão).
- O `GameStep` resolve o id com `GameData.TryGetSkill` (id desconhecido vira skill nula) e entrega ao `GameWorld`, que repassa à zona da sessão. A zona **só enfileira**.
- Os pedidos são tratados numa fase própria do `Zone.Step`, na ordem de chegada, **depois** da IA dos monstros e **antes** dos ataques básicos. A fase roda também em zona segura, para mandar a recusa.
- No começo do `Step`, antes de tudo, os efeitos vencidos saem (fim quando `agora ≥ fim`).

## Ordem de validação

A primeira regra que falha decide. A recusa manda `SkillRejected` (com o id como veio e o motivo) **só a quem pediu** e não gasta mana nem inicia a recarga.

1. Sessão fora da zona, sem perfil de combate ou jogador morto: ignorado, sem resposta (como os outros comandos de jogador morto).
2. Skill desconhecida: inexistente, não aprendida, de outra classe ou com `requiredLevel` acima do nível → `UnknownSkill`.
3. Forma do pedido incompatível com o tipo de alvo (`UseSkillAtPoint` com skill que não é de área, `UseSkill` com skill de área) → `InvalidTarget`.
4. Skill ofensiva (`inimigo` ou `area_no_chao`) em zona segura → `SafeZone`.
5. Recarga que ainda não venceu → `OnCooldown`.
6. Mana atual menor que `manaCost` → `NotEnoughMana`.
7. Alvo inválido → `InvalidTarget`:
   - `inimigo`: entidade da zona, visível à sessão (área de interesse), do tipo monstro, viva e que não está voltando ao ponto; ou, desde a #238, um jogador que quem lança pode bater pelas regras de PvP (`docs/tecnico/pvp.md`: fora da zona segura, os dois no nível 20 ou mais, fora do mesmo grupo, alvo marcado, com karma ou escolhido pelo `ForceAttack`);
   - `aliado`: jogador (o próprio ou outro) vivo e visível;
   - `proprio`: sempre o próprio (as regras 8 e 9 não valem);
   - `area_no_chao`: tile dentro da grade e livre.
8. Distância de Chebyshev de quem usa até o alvo (ou o ponto) maior que `rangeTiles` → `OutOfRange`.
9. Sem linha de visão (`LineOfSight`, a mesma do ataque básico) de quem usa até o alvo ou o ponto → `NoLineOfSight`.

## Uso aceito

1. Gasta a mana (`Vitals.TrySpendMp`) e marca a recarga em `agora + cooldownMs`. Recarga 0 não bloqueia o próximo uso.
2. Envia `SkillUsed` a quem vê quem usou e sempre a ele (o cliente marca a recarga na barra com o `SkillUsed` próprio).
3. Aplica os efeitos **em ordem** em cada alvo. Num alvo que morreu por um efeito, os efeitos seguintes da mesma skill não se aplicam.

Alvos da área lançada por jogador: todos os monstros vivos, que não estão voltando ao ponto, a no máximo `areaRadiusTiles` (Chebyshev) do tile central e com linha de visão **a partir do tile central**, na ordem das entidades da zona. Jogadores e NPCs nunca são atingidos pela área de jogador, nem com o PvP da #238 (decidido por delegação, a revisar: só a skill `inimigo` de alvo único atinge jogador, e o dano ou o debuff dela conta como golpe de PvP e aplica a marcação; cura e buff não marcam; ver `docs/tecnico/pvp.md`). A área lançada por chefe segue a mesma regra com os jogadores vivos no lugar dos monstros (ver "Monstro como lançador"). Área sem ninguém dentro vale igual: gasta mana, inicia a recarga e põe quem usou em combate.

### Efeitos

- `dano`: `power + ataque do tipo × attackPercent / 100 − defesa do mesmo tipo do alvo`, com a mesma variação ±10 % e o mínimo 1 do ataque básico (`SkillFormulas`). Tira vida, soma o dano efetivo na tabela de dano do monstro de ponto (quem recebe a experiência, como no ataque básico), envia `EntityDamaged` com o mesmo envio do ataque básico e provoca o monstro que sobreviveu. O monstro que chega a 0 sai no fim do passo, pela fase de mortes, e o abate entra em `Kills`.
- `debuff`: aplica o efeito com duração (abaixo) e provoca o monstro.
- `cura`: `power + ataque mágico × attackPercent / 100`, sem variação, até a vida máxima (`Vitals.Heal`; não cura morto). Envia `EntityHealed` (cura aplicada de fato e a vida do alvo em milésimos, com a regra de `TargetHpPermille`) a quem vê o alvo e sempre a quem curou e ao alvo.
- `buff` e `debuff`: modificador de atributo com duração. `valor` soma o valor; `porcentagem` soma `base × valor / 100`, truncado em direção a zero, sempre sobre o atributo **base**. Depois da soma valem os pisos de `StatCalculator` (vida, mana, intervalo e alcance ≥ 1, o resto ≥ 0).

### Efeitos com duração

- Cada entidade (jogador, monstro ou criatura) guarda os efeitos ativos: skill, posição do efeito na lista, modificador, se é debuff e o instante do fim.
- **Mesmo efeito** = mesma skill e mesma posição na lista: aplicar de novo **renova a duração**, sem acumular. Efeitos diferentes se somam.
- Ao entrar ou renovar, quem vê a entidade (e sempre ela) recebe `EffectApplied` com o tempo restante. Ao sair (venceu ou a entidade morreu), recebe `EffectRemoved`.
- Atributos **efetivos** = base (classe e nível do jogador, `StatsAt` do monstro no nível, ou os atributos dados à criatura) mais os modificadores ativos, com os pisos. São os usados em tudo: ataque básico, dano recebido, intervalo, alcance, regeneração. Mudança de vida ou mana máximas chama `Vitals.SetMax` com os efetivos: o atual é cortado quando o efeito some.
- **Lentidão** = `debuff` em `stepDurationMs` com valor positivo. O passo do monstro e o do jogador usam a duração efetiva (piso 50 ms); com modificador de passo, a diagonal é `round(passo efetivo × fator da diagonal da zona)`. Sem modificador, as durações atuais não mudam.
- Quem passa a ver uma entidade com efeitos recebe, depois do `EntitySpawned` (e do `EntityDied`, se for o caso), um `EffectApplied` por efeito ativo, com o tempo restante.

## Estado em combate

- Skill ofensiva aceita marca o último combate de quem usou (mesmo que a área não atinja ninguém) e de cada monstro atingido.
- Curar um jogador que está em combate marca o último combate de quem curou.
- Buff não muda o estado em combate.

## Morte, volta ao ponto e troca de zona

- A morte do jogador limpa todos os efeitos dele (com `EffectRemoved` para quem vê) e recalcula os atributos. A morte do monstro limpa os efeitos dele (quem o via recebe o `EntityDespawned`).
- Monstro voltando ao ponto não pode ser alvo de skill e perde os efeitos ao chegar ao ponto (com `EffectRemoved`).
- **Recargas não zeram** na morte.
- Na troca de zona (e no renascimento), os efeitos ativos e as recargas vão junto, com o tempo restante (`Zone.TryGetTransferState` e `Zone.Arrive`, `PlayerSkillState`). O perfil de combate transferido leva os atributos **base** e as skills aprendidas; a zona de destino recalcula os efetivos.
- Na subida de nível, a zona recebe os atributos base novos (`SetPlayerProgress`), recalcula os efetivos com os efeitos ativos e ajusta as máximas; o `GameStep` usa os efetivos devolvidos.
- Efeitos e recargas **não são gravados** no banco: somem ao desconectar. As skills aprendidas são gravadas (tabela `CharacterSkills`, ver `docs/tecnico/banco.md`).

## Monstro como lançador (tarefa 8.3)

Um monstro com a lista `skills` em `data/monsters.json` usa skills de monstro pela IA, na vez do ataque (regras em `docs/tecnico/monstros.md`, seção "Skills de monstro"). Não há pedido nem a validação acima: a IA confere ela mesma a recarga, o alcance e a linha de visão (as regras 5, 8 e 9) contra o jogador que persegue, e o uso segue o "Uso aceito" sem gastar mana (skill de monstro tem `manaCost` 0). A IA comum só usa skill de alvo `inimigo`.

- **Chefe (tarefa 8.7):** skill de monstro também pode ter alvo `area_no_chao` ou `proprio` (nunca `aliado`), mas só chefe a lista; quem a usa é o comportamento de chefe, não a IA comum (ver `docs/tecnico/chefes.md`). A área lançada por monstro atinge os **jogadores vivos** com perfil no raio e com linha de visão a partir do centro, na ordem das entidades, e nunca monstros (`AreaTargets` depende de quem lança: jogador atinge monstros, monstro atinge jogadores); o `SkillUsed` sai com alvo 0 e o tile. A skill `proprio` aplica os efeitos no próprio chefe (`EffectApplied` em monstro, atributos efetivos recalculados).
- **Jogador como alvo:** skill de monstro atinge jogador; skill de jogador só atinge jogador pelas regras de PvP da #238 (alvo único `inimigo`; o golpe marca e a morte tem matador; ver `docs/tecnico/pvp.md`). O `dano` em jogador envia `EntityDamaged`, põe a sessão em `DamagedSessions` e, com vida 0, mata o jogador pelo mesmo caminho do ataque básico do monstro (`EntityDied`, `Deaths`; a morte limpa os efeitos). O `debuff` em jogador envia `EffectApplied`, recalcula os atributos efetivos e põe a sessão em `StatusChangedSessions`.
- **Recargas do monstro:** ficam na entidade do monstro; o monstro reaparecido é entidade nova, sem recarga.
- **Quem conhece:** `GameData.IsUnlocked` e `SkillLearning.Check` nunca liberam nem ensinam skill sem classe (inclusive para classe nula); o mestre recusa por classe (`WrongClass`).

## Status do jogador

A zona expõe `StatusChangedSessions`: sessões cujo jogador gastou mana, foi curado ou teve os atributos mudados por efeito no passo (refeita a cada passo). O `GameWorld` junta as das zonas, e o `GameStep` copia os atributos efetivos para o personagem em jogo (`OnlineCharacter.SetStats`) e marca o `PlayerStatus` para sair no mesmo passo. O `PlayerStatus` leva os atributos efetivos.

## Mensagens (protocolo versão 9)

| Mensagem | Tag | Sentido | Conteúdo |
| --- | --- | --- | --- |
| `UseSkill` | 10 | cliente → servidor | id da skill e id da entidade alvo (ignorado em `proprio`) |
| `UseSkillAtPoint` | 11 | cliente → servidor | id da skill e o tile (x, y) |
| `SkillRejected` | 115 | servidor → cliente | id da skill e o motivo (`SkillRejectReason`) |
| `SkillUsed` | 116 | servidor → cliente | id de quem usou, id da skill, id do alvo (0 em área) e tile (x, y) |
| `EntityHealed` | 117 | servidor → cliente | id de quem curou, id do alvo, cura aplicada e vida do alvo em milésimos |
| `EffectApplied` | 118 | servidor → cliente | id da entidade, id da skill, posição do efeito, se é debuff e tempo restante em ms |
| `EffectRemoved` | 119 | servidor → cliente | id da entidade, id da skill e posição do efeito |

`SkillRejectReason` (byte, separado do `RejectReason` do handshake): `Unknown = 0`, `UnknownSkill = 1`, `InvalidTarget = 2`, `SafeZone = 3`, `OnCooldown = 4`, `NotEnoughMana = 5`, `OutOfRange = 6`, `NoLineOfSight = 7`. O dano de skill reaproveita `EntityDamaged` (tag 110). As tags 0 a 9 e 100 a 114 não mudaram.

## Testes

- `SkillDataLoaderTests`: carga das skills de teste e cada recusa do formato.
- `SkillFormulasTests`: dano e cura, modificadores em valor e porcentagem, pisos e passo efetivo.
- `SkillTests`: uso na zona sem rede (cada efeito, cada recusa, área, duração, renovação, morte, recarga, custo, combate, monstros, troca de zona e o `PlayerStatus` pelo `GameStep`), com as skills de teste carregadas junto com os dados reais (`TestSkills`). Os jogadores de teste já aprenderam todas as skills de teste da classe; o caso "liberada mas não aprendida → `UnknownSkill`" fica em `UnlockedButNotLearned_IsUnknownSkill_AndLearnedIsAccepted`.
- `SkillLearningTests`, `ClientActionBarTests` (antes `SkillBarTests`; barra de ação da #233 em `docs/tecnico/barra-de-acao.md`), `SkillTextsTests`, `SkillIconsTests` e `Persistence/SkillPersistenceTests`: ver `docs/tecnico/mestres-e-barra-de-skills.md`. O `SkillIconsTests` confere ícone só para as skills de classe (as de monstro não vão para a barra).
- `MonsterSkillTests` (tarefa 8.3): skill de monstro usada pela IA no alcance e com visão, fora do alcance (ataque básico ou nada), recarga, ordem da lista, o Acólito real aplicando o debuff, morte do jogador por skill e monstro voltando sem usar skill. As recusas de skill sem `classId` ficam em `SkillDataLoaderTests`; como o `TestSkills` troca as skills reais pelas de teste, ele também tira o campo `skills` dos monstros reais e o `selfSkillId` das fases dos chefes. Desde a tarefa 8.7, o `MonsterSkillTests` também confere que a IA comum pula skill de área e de alvo próprio; a área e o próprio dos chefes ficam em `BossZoneTests` (ver `docs/tecnico/chefes.md`).
