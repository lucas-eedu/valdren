using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Skills;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Um efeito com duração (<c>buff</c> ou <c>debuff</c>) ativo numa entidade
/// da zona. O mesmo efeito é a mesma skill e a mesma posição na lista
/// <c>effects</c>: aplicá-lo de novo renova a duração, sem acumular.
/// </summary>
/// <param name="SkillId">Id da skill que aplicou.</param>
/// <param name="EffectIndex">Posição do efeito na lista da skill.</param>
/// <param name="Modifier">Modificador de atributo.</param>
/// <param name="IsDebuff">Se é <c>debuff</c>.</param>
/// <param name="EndsAt">Instante (relógio do ciclo) em que o efeito sai: sai quando agora ≥ fim.</param>
public sealed record ActiveEffect(string SkillId, int EffectIndex, StatModifier Modifier, bool IsDebuff, TimeSpan EndsAt);

/// <summary>Efeito levado na troca de zona, com o tempo restante.</summary>
/// <param name="SkillId">Id da skill que aplicou.</param>
/// <param name="EffectIndex">Posição do efeito na lista da skill.</param>
/// <param name="Modifier">Modificador de atributo.</param>
/// <param name="IsDebuff">Se é <c>debuff</c>.</param>
/// <param name="Remaining">Tempo restante.</param>
public sealed record TransferredEffect(string SkillId, int EffectIndex, StatModifier Modifier, bool IsDebuff, TimeSpan Remaining);

/// <summary>
/// Estado das skills do jogador levado na troca de zona e no renascimento:
/// efeitos ativos e recargas, com o tempo restante de cada um.
/// </summary>
/// <param name="Effects">Efeitos ativos.</param>
/// <param name="Cooldowns">Id da skill → tempo restante da recarga.</param>
public sealed record PlayerSkillState(
    IReadOnlyList<TransferredEffect> Effects, IReadOnlyDictionary<string, TimeSpan> Cooldowns);

/// <summary>Uma skill aprendida com o mestre, registrada pela zona para o passo.</summary>
/// <param name="SessionId">Sessão do jogador que aprendeu.</param>
/// <param name="SkillId">Id da skill.</param>
public readonly record struct LearnedSkillEvent(long SessionId, string SkillId);

/// <summary>
/// Skills na zona (ver <c>docs/tecnico/skills.md</c>): fila de pedidos,
/// validação na ordem documentada, aplicação dos efeitos, efeitos com
/// duração e recargas.
/// </summary>
public sealed partial class Zone
{
    private readonly List<SkillRequest> _skillRequests = [];
    private readonly List<long> _statusChangedSessions = [];
    private readonly List<LearnedSkillEvent> _pendingLearned = [];
    private LearnedSkillEvent[] _learnedInStep = [];

    /// <summary>
    /// Sessões cujo jogador gastou mana, foi curado ou teve os atributos
    /// mudados por efeito no último <see cref="Step"/>, sem repetição; a lista
    /// é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> StatusChangedSessions => _statusChangedSessions;

    /// <summary>
    /// Skills aprendidas com o mestre no passo: as ensinadas desde o
    /// <see cref="Step"/> anterior (os pedidos de diálogo chegam antes do
    /// passo), na ordem em que aconteceram. A lista é refeita no começo de
    /// cada <see cref="Step"/>.
    /// </summary>
    public IReadOnlyList<LearnedSkillEvent> LearnedSkills => _learnedInStep;

    /// <summary>Ids das skills aprendidas pelo jogador da sessão, em ordem ordinal.</summary>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool TryGetLearnedSkills(long sessionId, out IReadOnlyList<string> skillIds)
    {
        if (_bySession.TryGetValue(sessionId, out var entity))
        {
            skillIds = entity.LearnedSkills.Order(StringComparer.Ordinal).ToArray();
            return true;
        }

        skillIds = [];
        return false;
    }

    /// <summary>
    /// Ação <c>ensinar-skill</c> do mestre (ver
    /// <c>docs/tecnico/mestres-e-barra-de-skills.md</c>). Sessão fora da zona
    /// ou jogador morto: ignorado sem resposta. Senão confere, nesta ordem,
    /// skill inexistente, mestre a mais de
    /// <see cref="ZoneOptions.NpcInteractRangeTiles"/> (Chebyshev; NPC fora da
    /// zona conta como longe), classe, nível e skill já aprendida (ver
    /// <see cref="SkillLearning"/>); a recusa manda só ao jogador o
    /// <see cref="SkillLearnRejected"/> e não muda nada. Aceito: a skill entra
    /// nas aprendidas do jogador, vai para <see cref="LearnedSkills"/> e o
    /// jogador recebe o <see cref="SkillLearned"/>.
    /// </summary>
    /// <param name="sessionId">Sessão do jogador.</param>
    /// <param name="npcEntityId">Id da entidade do mestre.</param>
    /// <param name="skillId">Id da skill da escolha.</param>
    /// <returns><c>true</c> quando aprendeu (o diálogo fecha); <c>false</c> na recusa ou quando ignorado.</returns>
    public bool TeachSkill(long sessionId, int npcEntityId, string? skillId)
    {
        if (!_bySession.TryGetValue(sessionId, out var player) || IsDeadPlayer(player))
        {
            return false;
        }

        SkillData? skill = null;
        _npcData?.TryGetSkill(skillId, out skill);
        var distance = _byId.TryGetValue(npcEntityId, out var npc)
            ? TileDistance.Chebyshev(player.X, player.Y, npc.X, npc.Y)
            : int.MaxValue;
        if (SkillLearning.Check(skill, player.ClassId, player.Level, player.LearnedSkills, distance, _npcRange) is { } reason)
        {
            Send(player, new SkillLearnRejected(skillId ?? string.Empty, reason));
            return false;
        }

        player.LearnedSkills.Add(skill!.Id);
        _pendingLearned.Add(new LearnedSkillEvent(sessionId, skill.Id));
        Send(player, new SkillLearned(skill.Id));
        return true;
    }

    /// <summary>Começo do passo: as aprendidas desde o passo anterior passam a ser as do passo.</summary>
    private void RollLearnedSkills()
    {
        _learnedInStep = _pendingLearned.ToArray();
        _pendingLearned.Clear();
    }

    /// <summary>
    /// Enfileira o pedido de skill com alvo da sessão; é tratado na fase das
    /// skills do próximo <see cref="Step"/>, na ordem de chegada.
    /// </summary>
    /// <param name="sessionId">Sessão que pede.</param>
    /// <param name="skill">Skill resolvida pelo id nos dados do jogo; nula se o id não existe.</param>
    /// <param name="skillId">Id como veio no pedido (volta no <see cref="SkillRejected"/>).</param>
    /// <param name="targetEntityId">Id da entidade alvo (ignorado em <c>proprio</c>).</param>
    public void UseSkill(long sessionId, SkillData? skill, string skillId, int targetEntityId) =>
        _skillRequests.Add(new SkillRequest(sessionId, skill, skillId ?? string.Empty, AtPoint: false, targetEntityId, 0, 0));

    /// <summary>Enfileira o pedido de skill de área num tile (ver <see cref="UseSkill"/>).</summary>
    /// <param name="sessionId">Sessão que pede.</param>
    /// <param name="skill">Skill resolvida pelo id; nula se o id não existe.</param>
    /// <param name="skillId">Id como veio no pedido.</param>
    /// <param name="x">Coluna do tile central.</param>
    /// <param name="y">Fileira do tile central.</param>
    public void UseSkillAtPoint(long sessionId, SkillData? skill, string skillId, int x, int y) =>
        _skillRequests.Add(new SkillRequest(sessionId, skill, skillId ?? string.Empty, AtPoint: true, 0, x, y));

    /// <summary>Lê os atributos efetivos (base mais efeitos) de uma entidade.</summary>
    /// <returns><c>false</c> se não há entidade com esse id ou ela não tem perfil de combate.</returns>
    public bool TryGetStats(int entityId, out CharacterStats stats)
    {
        if (_byId.TryGetValue(entityId, out var entity) && entity.Stats is { } found)
        {
            stats = found;
            return true;
        }

        stats = null!;
        return false;
    }

    /// <summary>Efeitos ativos da entidade, na ordem em que entraram; vazio se ela não existe.</summary>
    public IReadOnlyList<ActiveEffect> GetEffects(int entityId) =>
        _byId.TryGetValue(entityId, out var entity) ? entity.Effects.ToArray() : [];

    /// <summary>Instante em que a recarga da skill libera para a sessão; <c>null</c> sem recarga marcada.</summary>
    public TimeSpan? GetCooldownEnd(long sessionId, string skillId) =>
        _bySession.TryGetValue(sessionId, out var entity) && entity.Cooldowns.TryGetValue(skillId, out var end)
            ? end
            : null;

    /// <summary>Lê o estado das skills da sessão para levar a outra zona (tempo restante de cada coisa).</summary>
    private PlayerSkillState SkillStateOf(Entity entity, TimeSpan now)
    {
        var effects = entity.Effects
            .Where(e => e.EndsAt > now)
            .Select(e => new TransferredEffect(e.SkillId, e.EffectIndex, e.Modifier, e.IsDebuff, e.EndsAt - now))
            .ToArray();
        var cooldowns = entity.Cooldowns
            .Where(c => c.Value > now)
            .ToDictionary(c => c.Key, c => c.Value - now, StringComparer.Ordinal);
        return new PlayerSkillState(effects, cooldowns);
    }

    /// <summary>Restaura na entidade recém-chegada os efeitos e as recargas trazidos.</summary>
    private void RestoreSkillState(Entity entity, PlayerSkillState? state, TimeSpan now)
    {
        if (state is null)
        {
            return;
        }

        foreach (var (skillId, remaining) in state.Cooldowns)
        {
            if (remaining > TimeSpan.Zero)
            {
                entity.Cooldowns[skillId] = now + remaining;
            }
        }

        var added = false;
        foreach (var effect in state.Effects)
        {
            if (effect.Remaining > TimeSpan.Zero)
            {
                entity.Effects.Add(new ActiveEffect(
                    effect.SkillId, effect.EffectIndex, effect.Modifier, effect.IsDebuff, now + effect.Remaining));
                added = true;
            }
        }

        if (added)
        {
            RecomputeStats(entity);
        }
    }

    /// <summary>
    /// Começo do passo: tira os efeitos vencidos (agora ≥ fim) de cada
    /// entidade, envia o <see cref="EffectRemoved"/> a quem a vê e recalcula
    /// os atributos.
    /// </summary>
    private void ExpireEffects(TimeSpan now)
    {
        foreach (var entity in _entities)
        {
            if (entity.Effects.Count == 0)
            {
                continue;
            }

            var expired = entity.Effects.Where(e => now >= e.EndsAt).ToArray();
            if (expired.Length == 0)
            {
                continue;
            }

            foreach (var effect in expired)
            {
                entity.Effects.Remove(effect);
                SendToViewers(entity, new EffectRemoved(entity.Id, effect.SkillId, effect.EffectIndex));
            }

            RecomputeStats(entity);
        }
    }

    /// <summary>
    /// Tira todos os efeitos da entidade (morte, monstro de volta ao ponto) e
    /// recalcula os atributos. Com <paramref name="notify"/>, quem a vê recebe
    /// um <see cref="EffectRemoved"/> por efeito.
    /// </summary>
    private void ClearEffects(Entity entity, bool notify)
    {
        if (entity.Effects.Count == 0)
        {
            return;
        }

        var removed = entity.Effects.ToArray();
        entity.Effects.Clear();
        if (notify)
        {
            foreach (var effect in removed)
            {
                SendToViewers(entity, new EffectRemoved(entity.Id, effect.SkillId, effect.EffectIndex));
            }
        }

        RecomputeStats(entity);
    }

    /// <summary>
    /// Atributos efetivos = base mais os modificadores dos efeitos ativos, com
    /// os pisos; vida e mana máximas acompanham (o atual é cortado quando a
    /// máxima cai). Jogador entra em <see cref="StatusChangedSessions"/>.
    /// </summary>
    private void RecomputeStats(Entity entity)
    {
        if (entity.BaseStats is not { } baseStats)
        {
            return;
        }

        var effective = StatModifier.Apply(baseStats, entity.Effects.Select(e => e.Modifier));
        entity.Stats = effective;
        entity.Vitals?.SetMax(effective.MaxHp, effective.MaxMp);
        MarkStatusChanged(entity);
    }

    private void MarkStatusChanged(Entity entity)
    {
        if (entity.HasSession && !_statusChangedSessions.Contains(entity.SessionId))
        {
            _statusChangedSessions.Add(entity.SessionId);
        }
    }

    /// <summary>Duração efetiva do passo, a partir da base, com os efeitos de passo ativos.</summary>
    private static int EffectiveStepMs(Entity entity, int baseMs) =>
        StatModifier.ApplyToStepDuration(baseMs, entity.Effects.Select(e => e.Modifier));

    private static bool HasStepModifier(Entity entity) =>
        StatModifier.AffectsStep(entity.Effects.Select(e => e.Modifier));

    /// <summary>
    /// Fase das skills: trata os pedidos na ordem de chegada (também em zona
    /// segura, para mandar a recusa) e esvazia a fila.
    /// </summary>
    private void ProcessSkillRequests(TimeSpan now)
    {
        if (_skillRequests.Count == 0)
        {
            return;
        }

        var requests = _skillRequests.ToArray();
        _skillRequests.Clear();
        foreach (var request in requests)
        {
            HandleSkill(request, now);
        }
    }

    /// <summary>
    /// Valida um pedido na ordem de <c>docs/tecnico/skills.md</c> (a primeira
    /// falha decide e só quem pediu recebe o <see cref="SkillRejected"/>, sem
    /// gastar nada) e, se aceito, aplica a skill.
    /// </summary>
    private void HandleSkill(SkillRequest request, TimeSpan now)
    {
        // 1. Fora da zona, sem perfil de combate ou morto: ignorado sem resposta.
        if (!_bySession.TryGetValue(request.SessionId, out var caster)
            || caster.Stats is null
            || caster.Vitals is not { } vitals
            || vitals.IsDead)
        {
            return;
        }

        if (Validate(request, caster, vitals, now, out var target) is { } reason)
        {
            Send(caster, new SkillRejected(request.SkillId, reason));
            return;
        }

        Apply(request.Skill!, caster, vitals, target, request.X, request.Y, now);
    }

    /// <summary>
    /// Passos 2 a 9 da validação. Devolve <c>null</c> quando o pedido vale,
    /// com o alvo resolvido (nulo em área).
    /// </summary>
    private SkillRejectReason? Validate(SkillRequest request, Entity caster, Vitals vitals, TimeSpan now, out Entity? target)
    {
        target = null;

        // 2. Skill desconhecida: inexistente, não aprendida, de outra classe ou acima do nível.
        if (request.Skill is not { } skill
            || !caster.LearnedSkills.Contains(skill.Id)
            || !GameData.IsUnlocked(skill, caster.ClassId, caster.Level))
        {
            return SkillRejectReason.UnknownSkill;
        }

        // 3. Forma do pedido incompatível com o tipo de alvo.
        var isArea = skill.TargetType == SkillTargetType.GroundArea;
        if (request.AtPoint != isArea)
        {
            return SkillRejectReason.InvalidTarget;
        }

        // 4. Ofensiva em zona segura.
        if (skill.IsOffensive && _isSafe)
        {
            return SkillRejectReason.SafeZone;
        }

        // 5. Recarga.
        if (caster.Cooldowns.TryGetValue(skill.Id, out var readyAt) && now < readyAt)
        {
            return SkillRejectReason.OnCooldown;
        }

        // 6. Mana.
        if (vitals.CurrentMp < skill.ManaCost)
        {
            return SkillRejectReason.NotEnoughMana;
        }

        // 7. Alvo.
        int x;
        int y;
        switch (skill.TargetType)
        {
            case SkillTargetType.Self:
                target = caster;
                return null;

            case SkillTargetType.GroundArea:
                if (!IsFreeTile(request.X, request.Y))
                {
                    return SkillRejectReason.InvalidTarget;
                }

                (x, y) = (request.X, request.Y);
                break;

            default:
                if (!_byId.TryGetValue(request.TargetEntityId, out var found)
                    || !(ReferenceEquals(found, caster) || Sees(caster, found.X, found.Y))
                    || !(IsValidTarget(skill.TargetType, found)
                        || (skill.TargetType == SkillTargetType.Enemy && CanHitPlayer(caster, found, now))))
                {
                    return SkillRejectReason.InvalidTarget;
                }

                target = found;
                (x, y) = (found.X, found.Y);
                break;
        }

        // 8. Alcance (Chebyshev).
        if (TileDistance.Chebyshev(caster.X, caster.Y, x, y) > skill.RangeTiles)
        {
            return SkillRejectReason.OutOfRange;
        }

        // 9. Linha de visão.
        if (!LineOfSight.HasLineOfSight(_grid, caster.X, caster.Y, x, y))
        {
            return SkillRejectReason.NoLineOfSight;
        }

        return null;
    }

    /// <summary>
    /// Skill de monstro na vez de atacar (chamada por
    /// <see cref="TryMonsterAttack"/>, que já conferiu o monstro em
    /// perseguição, vivo, o alvo jogador vivo e o intervalo vencido). Percorre
    /// as skills do ponto na ordem da lista e usa a primeira com recarga
    /// vencida, alvo a no máximo o alcance dela (Chebyshev) e com linha de
    /// visão, as mesmas regras do jogador. Sem pedido, sem mana (custo 0) e
    /// sempre contra o jogador perseguido. Skills que não são de alvo
    /// <c>inimigo</c> (área e próprio) são puladas: só o comportamento de
    /// chefe as usa (ver <c>docs/tecnico/chefes.md</c>).
    /// </summary>
    /// <returns><c>true</c> se usou uma skill.</returns>
    private bool TryMonsterSkill(Entity monster, MonsterBrain brain, Vitals vitals, Entity target, TimeSpan now)
    {
        var distance = TileDistance.Chebyshev(monster.X, monster.Y, target.X, target.Y);
        foreach (var skill in brain.Point.Skills)
        {
            if (skill.TargetType != SkillTargetType.Enemy
                || (monster.Cooldowns.TryGetValue(skill.Id, out var readyAt) && now < readyAt)
                || distance > skill.RangeTiles
                || !LineOfSight.HasLineOfSight(_grid, monster.X, monster.Y, target.X, target.Y))
            {
                continue;
            }

            Apply(skill, monster, vitals, target, target.X, target.Y, now);
            return true;
        }

        return false;
    }

    /// <summary>
    /// <c>inimigo</c>: monstro vivo, com perfil, que não está voltando ao
    /// ponto. <c>aliado</c>: jogador vivo com perfil (o próprio ou outro).
    /// Jogador como alvo <c>inimigo</c> é conferido à parte, pelas regras de
    /// PvP (<see cref="CanHitPlayer"/>, ver <c>docs/tecnico/pvp.md</c>).
    /// </summary>
    private static bool IsValidTarget(SkillTargetType type, Entity entity) => type switch
    {
        SkillTargetType.Enemy => IsHittableMonster(entity),
        SkillTargetType.Ally => IsLivingPlayer(entity),
        _ => false,
    };

    private static bool IsHittableMonster(Entity entity) =>
        entity.Kind == EntityKind.Monster
        && entity.Stats is not null
        && entity.Vitals is { IsDead: false }
        && entity.Brain is not { State: MonsterState.Return };

    /// <summary>
    /// Uso aceito: gasta a mana, marca a recarga, envia o
    /// <see cref="SkillUsed"/> e aplica os efeitos em ordem em cada alvo.
    /// </summary>
    private void Apply(SkillData skill, Entity caster, Vitals vitals, Entity? target, int pointX, int pointY, TimeSpan now)
    {
        vitals.TrySpendMp(skill.ManaCost);
        if (skill.ManaCost > 0)
        {
            MarkStatusChanged(caster);
        }

        caster.Cooldowns[skill.Id] = now + TimeSpan.FromMilliseconds(skill.CooldownMs);
        if (skill.IsOffensive)
        {
            caster.LastCombatAt = now;
        }

        var used = target is null
            ? new SkillUsed(caster.Id, skill.Id, 0, pointX, pointY)
            : new SkillUsed(caster.Id, skill.Id, target.Id, target.X, target.Y);
        SendToViewers(caster, used);

        var targets = target is null ? AreaTargets(skill, caster, pointX, pointY) : [target];
        foreach (var hit in targets)
        {
            for (var i = 0; i < skill.Effects.Count; i++)
            {
                if (hit.Vitals is { IsDead: true })
                {
                    break;
                }

                ApplyEffect(skill, i, caster, hit, now);
            }
        }
    }

    /// <summary>
    /// Alvos da área, a no máximo o raio (Chebyshev) do tile central e com
    /// linha de visão a partir dele, na ordem das entidades. Lançada por
    /// jogador: monstros vivos que não estão voltando ao ponto (jogadores e
    /// NPCs nunca entram, nem com PvP; ver <c>docs/tecnico/pvp.md</c>). Lançada por monstro (chefe): jogadores vivos com
    /// perfil (monstros e NPCs nunca entram).
    /// </summary>
    private Entity[] AreaTargets(SkillData skill, Entity caster, int x, int y)
    {
        Func<Entity, bool> fits = caster.HasSession ? IsHittableMonster : IsLivingPlayer;
        return _entities
            .Where(e => fits(e)
                && TileDistance.Chebyshev(x, y, e.X, e.Y) <= skill.AreaRadiusTiles
                && LineOfSight.HasLineOfSight(_grid, x, y, e.X, e.Y))
            .ToArray();
    }

    private void ApplyEffect(SkillData skill, int index, Entity caster, Entity target, TimeSpan now)
    {
        var effect = skill.Effects[index];
        switch (effect.Type)
        {
            case SkillEffectType.Damage:
                ApplyDamage(effect, caster, target, now);
                break;

            case SkillEffectType.Heal:
                ApplyHeal(effect, caster, target, now);
                break;

            case SkillEffectType.Debuff:
                ApplyTimedEffect(skill, index, effect, target, now);
                target.LastCombatAt = now;
                if (target.Brain is not null)
                {
                    Provoke(target, caster, now);
                }

                // Debuff de jogador em jogador conta como golpe de PvP (marca quem lançou).
                if (caster.HasSession && target.HasSession && !ReferenceEquals(caster, target))
                {
                    OnPlayerHitPlayer(caster, target, now);
                }

                break;

            default:
                ApplyTimedEffect(skill, index, effect, target, now);
                break;
        }
    }

    /// <summary>
    /// Dano de skill: tira vida, soma na tabela de dano do monstro de ponto
    /// (limitado à vida que ele tinha), envia o <see cref="EntityDamaged"/>
    /// como o ataque básico e provoca o monstro que sobreviveu. Jogador
    /// atingido (por skill de monstro, ou de jogador pelas regras de PvP)
    /// entra em <see cref="DamagedSessions"/> e, com vida 0, morre como no
    /// ataque básico (ver <see cref="KillPlayer"/>); vindo de jogador, o golpe
    /// aplica a marcação e quem lançou é o matador.
    /// </summary>
    private void ApplyDamage(SkillEffectData effect, Entity caster, Entity target, TimeSpan now)
    {
        if (caster.Stats is not { } casterStats || target.Stats is not { } targetStats || target.Vitals is not { } targetVitals)
        {
            return;
        }

        var damage = SkillFormulas.ComputeDamage(effect, casterStats, targetStats, _random);
        var hpBefore = targetVitals.CurrentHp;
        targetVitals.TakeDamage(damage);
        target.Brain?.AddDamage(caster.Id, Math.Min(damage, hpBefore));
        target.LastCombatAt = now;

        SendDamage(caster, target, new EntityDamaged(caster.Id, target.Id, damage, HpPermille(targetVitals)));

        if (target.Brain is not null && !targetVitals.IsDead)
        {
            Provoke(target, caster, now);
        }

        if (target.HasSession)
        {
            if (!_damagedSessions.Contains(target.SessionId))
            {
                _damagedSessions.Add(target.SessionId);
            }

            var byPlayer = caster.HasSession && !ReferenceEquals(caster, target);
            if (byPlayer)
            {
                OnPlayerHitPlayer(caster, target, now);
            }

            if (targetVitals.IsDead)
            {
                KillPlayer(target, byPlayer ? caster : null);
            }
        }
    }

    /// <summary>
    /// Cura: sobe a vida até a máxima, envia o <see cref="EntityHealed"/> a
    /// quem vê o alvo e sempre a quem curou e ao alvo. Curar um jogador em
    /// combate põe quem curou em combate.
    /// </summary>
    private void ApplyHeal(SkillEffectData effect, Entity caster, Entity target, TimeSpan now)
    {
        if (caster.Stats is not { } casterStats || target.Vitals is not { } targetVitals)
        {
            return;
        }

        if (IsInCombat(target, now))
        {
            caster.LastCombatAt = now;
        }

        var healed = targetVitals.Heal(SkillFormulas.Heal(effect, casterStats));
        if (healed > 0)
        {
            MarkStatusChanged(target);
        }

        SendDamage(caster, target, new EntityHealed(caster.Id, target.Id, healed, HpPermille(targetVitals)));
    }

    /// <summary>
    /// <c>buff</c>/<c>debuff</c>: o mesmo efeito (mesma skill e posição)
    /// renova a duração sem acumular; efeito novo entra e os atributos são
    /// recalculados. Quem vê a entidade (e ela) recebe o <see cref="EffectApplied"/>.
    /// </summary>
    private void ApplyTimedEffect(SkillData skill, int index, SkillEffectData effect, Entity target, TimeSpan now)
    {
        if (target.BaseStats is null)
        {
            return;
        }

        var isDebuff = effect.Type == SkillEffectType.Debuff;
        var active = new ActiveEffect(
            skill.Id, index, effect.Modifier, isDebuff, now + TimeSpan.FromMilliseconds(effect.DurationMs));
        var existing = target.Effects.FindIndex(e => e.SkillId == skill.Id && e.EffectIndex == index);
        if (existing >= 0)
        {
            target.Effects[existing] = active;
        }
        else
        {
            target.Effects.Add(active);
            RecomputeStats(target);
        }

        SendToViewers(target, new EffectApplied(target.Id, skill.Id, index, isDebuff, effect.DurationMs));
    }

    /// <summary>
    /// Envia ao receptor um <see cref="EffectApplied"/> por efeito ativo da
    /// entidade, com o tempo restante (quem passou a vê-la).
    /// </summary>
    private void SendActiveEffects(Entity receiver, Entity subject)
    {
        if (subject.Effects.Count == 0)
        {
            return;
        }

        var now = _clock.Elapsed;
        foreach (var effect in subject.Effects)
        {
            var remaining = (int)Math.Clamp(Math.Ceiling((effect.EndsAt - now).TotalMilliseconds), 1, int.MaxValue);
            Send(receiver, new EffectApplied(subject.Id, effect.SkillId, effect.EffectIndex, effect.IsDebuff, remaining));
        }
    }

    /// <summary>Pedido de skill na fila da zona.</summary>
    private sealed record SkillRequest(
        long SessionId, SkillData? Skill, string SkillId, bool AtPoint, int TargetEntityId, int X, int Y);
}
