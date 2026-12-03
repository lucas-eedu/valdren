using Valdren.Server.World.Bosses;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Skills;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Chefes na zona (ver <c>docs/tecnico/chefes.md</c>): a fase dos chefes no
/// passo (fases da vida, ajudantes chamados, skill própria da fase, troca de
/// alvo e skill de área), o sumiço dos ajudantes, o reinício da luta e o
/// crédito do objetivo <c>chefe</c>. As decisões são de
/// <see cref="IBossBehavior"/> e o estado da luta é do <see cref="BossFight"/>;
/// aqui elas só são aplicadas.
/// </summary>
public sealed partial class Zone
{
    /// <summary>
    /// Distância máxima (Chebyshev) do tile atual do chefe em que os ajudantes
    /// surgem. PROVISÓRIO (docs/design/2026-12-02-valores-provisorios-chefes.md).
    /// </summary>
    public const int SummonRadiusTiles = 2;

    // Ajudantes que devem sumir; saem da zona fora dos laços sobre as entidades.
    private readonly List<Entity> _pendingSummonDespawns = [];

    /// <summary>Ids dos ajudantes vivos chamados pelo chefe, na ordem do chamado.</summary>
    /// <returns>Vazia se não há chefe vivo com esse id na zona.</returns>
    public IReadOnlyList<int> GetBossHelpers(int bossEntityId) =>
        _byId.TryGetValue(bossEntityId, out var boss) && boss.Brain?.Boss is { } fight ? fight.HelperIds.ToArray() : [];

    /// <summary>Diz se a fase da posição indicada (na ordem dos dados) já disparou na luta atual do chefe.</summary>
    /// <returns><c>false</c> também se não há chefe vivo com esse id na zona.</returns>
    public bool IsBossPhaseTriggered(int bossEntityId, int phaseIndex) =>
        _byId.TryGetValue(bossEntityId, out var boss) && boss.Brain?.Boss is { } fight && fight.IsTriggered(phaseIndex);

    /// <summary>
    /// Fase dos chefes do passo, depois dos ataques dos jogadores e antes dos
    /// ataques dos monstros: cada chefe vivo em perseguição, na ordem das
    /// entidades, confere as fases (chama os ajudantes e usa a skill própria
    /// de cada fase disparada, na ordem dos dados), troca de alvo pelo
    /// comportamento e lança a skill de área quando a recarga venceu.
    /// </summary>
    private void ProcessBosses(TimeSpan now)
    {
        var bosses = _entities.Where(e => e.Brain?.Boss is not null).ToArray();
        foreach (var boss in bosses)
        {
            var brain = boss.Brain!;
            if (brain.State != MonsterState.Chase
                || boss.Vitals is not { IsDead: false } vitals
                || !_byId.ContainsKey(boss.Id))
            {
                continue;
            }

            var fight = brain.Boss!;
            foreach (var phase in fight.CheckPhases(vitals.CurrentHp, vitals.MaxHp))
            {
                if (phase.HasSummon)
                {
                    SummonHelpers(boss, brain, fight, phase, now);
                }

                if (phase.SelfSkillId is { } selfSkillId)
                {
                    UseSelfSkill(boss, brain, vitals, selfSkillId, now);
                }
            }

            if (brain.Behavior is not { } behavior || brain.State != MonsterState.Chase)
            {
                continue;
            }

            var chosen = behavior.ChooseTarget(brain.Damage, IsLivingPlayerId, boss.TargetId);
            if (chosen != boss.TargetId)
            {
                boss.TargetId = chosen;
            }

            if (behavior.UsesAreaSkill)
            {
                TryBossAreaSkill(boss, brain, fight, behavior, vitals, now);
            }
        }

        FlushSummonDespawns();
    }

    /// <summary>
    /// Chama os ajudantes da fase: cada um num tile sorteado (sorteio de
    /// comportamento), livre, fora de saída, diferente do tile do chefe e dos
    /// outros chamados agora, a no máximo <see cref="SummonRadiusTiles"/> do
    /// tile atual do chefe; sem tile, surgem menos. Id novo, vida cheia, o
    /// nível da fase, as skills do monstro, já perseguindo o alvo atual do chefe.
    /// </summary>
    private void SummonHelpers(Entity boss, MonsterBrain brain, BossFight fight, BossPhaseData phase, TimeSpan now)
    {
        if (_npcData is null || phase.SummonMonsterId is not { } monsterId || !_npcData.TryGetMonster(monsterId, out var data))
        {
            return;
        }

        var where = $"O chamado do chefe '{brain.Point.Monster.Id}' na zona '{_zoneId}'";
        var point = new MonsterSpawnPoint(
            brain.Point.X,
            brain.Point.Y,
            data,
            phase.SummonLevel,
            phase.SummonCount,
            SummonRadiusTiles,
            ResolveMonsterSkills(where, data, _npcData))
        {
            IsSummon = true,
        };

        var tiles = new List<(int X, int Y)>();
        for (var y = boss.Y - SummonRadiusTiles; y <= boss.Y + SummonRadiusTiles; y++)
        {
            for (var x = boss.X - SummonRadiusTiles; x <= boss.X + SummonRadiusTiles; x++)
            {
                if ((x != boss.X || y != boss.Y) && IsFreeTile(x, y) && IsMonsterTile(x, y))
                {
                    tiles.Add((x, y));
                }
            }
        }

        var stats = data.StatsAt(phase.SummonLevel);
        for (var i = 0; i < phase.SummonCount && tiles.Count > 0; i++)
        {
            var index = Math.Clamp(_behaviorRandom.Next(0, tiles.Count), 0, tiles.Count - 1);
            var (tx, ty) = tiles[index];
            tiles.RemoveAt(index);

            var helper = new Entity(_ids.Next(), sessionId: 0, hasSession: false, data.Name, EntityKind.Monster, phase.SummonLevel, tx, ty)
            {
                BaseStats = stats,
                Stats = stats,
                Vitals = Vitals.FromStats(stats),
                Attack = data.BasicAttack,
                Brain = new MonsterBrain(point) { State = MonsterState.Chase, IsSummon = true, SummonerId = boss.Id },
                TargetId = boss.TargetId,
                LastCombatAt = now,
            };
            Register(helper);
            point.AddMember(helper.Id);
            fight.AddHelper(helper.Id);
            AnnounceArrival(helper);
        }
    }

    /// <summary>A skill própria da fase (alvo <c>proprio</c>, da lista do chefe), aplicada no próprio chefe.</summary>
    private void UseSelfSkill(Entity boss, MonsterBrain brain, Vitals vitals, string skillId, TimeSpan now)
    {
        foreach (var skill in brain.Point.Skills)
        {
            if (skill.TargetType == SkillTargetType.Self && string.Equals(skill.Id, skillId, StringComparison.Ordinal))
            {
                Apply(skill, boss, vitals, boss, boss.X, boss.Y, now);
                return;
            }
        }
    }

    /// <summary>
    /// A skill de área do chefe (a primeira <c>area_no_chao</c> da lista dele),
    /// se a recarga venceu: o centro é o tile de um jogador vivo, a no máximo
    /// o alcance dela e com linha de visão, escolhido pelo comportamento;
    /// nenhum serve, não lança (tenta de novo no passo seguinte). Não ocupa a
    /// vez do ataque básico.
    /// </summary>
    private void TryBossAreaSkill(
        Entity boss, MonsterBrain brain, BossFight fight, IBossBehavior behavior, Vitals vitals, TimeSpan now)
    {
        if (fight.NextAreaSkillAt is { } readyAt && now < readyAt)
        {
            return;
        }

        SkillData? area = null;
        foreach (var skill in brain.Point.Skills)
        {
            if (skill.TargetType == SkillTargetType.GroundArea)
            {
                area = skill;
                break;
            }
        }

        if (area is null)
        {
            return;
        }

        var candidates = _entities
            .Where(e => IsLivingPlayer(e)
                && TileDistance.Chebyshev(boss.X, boss.Y, e.X, e.Y) <= area.RangeTiles
                && LineOfSight.HasLineOfSight(_grid, boss.X, boss.Y, e.X, e.Y))
            .Select(e => (e.X, e.Y))
            .ToArray();
        if (behavior.ChooseAreaTile(candidates, _behaviorRandom) is not { } tile)
        {
            return;
        }

        fight.NextAreaSkillAt = now + TimeSpan.FromMilliseconds(area.CooldownMs);
        Apply(area, boss, vitals, null, tile.X, tile.Y, now);
    }

    /// <summary>Jogador vivo com perfil, nesta zona, com o id.</summary>
    private bool IsLivingPlayerId(int entityId) => TryGetLivingPlayer(entityId, out _);

    /// <summary>
    /// Reinício da luta do chefe (chegou ao ponto ou foi teleportado a ele):
    /// fases de novo disponíveis, skill de área pronta e os ajudantes vivos somem.
    /// Monstro que não é chefe: nada acontece.
    /// </summary>
    private void ResetBossFight(MonsterBrain brain)
    {
        if (brain.Boss is not { } fight)
        {
            return;
        }

        fight.Reset();
        SendHelpersAway(fight);
    }

    /// <summary>
    /// Depois da morte de um monstro: ajudante sai da lista do chefe dono;
    /// chefe faz os ajudantes vivos sumirem.
    /// </summary>
    private void OnBossOrHelperDied(Entity monster, MonsterBrain brain)
    {
        if (brain.IsSummon)
        {
            if (brain.SummonerId is { } summonerId
                && _byId.TryGetValue(summonerId, out var summoner)
                && summoner.Brain?.Boss is { } summonerFight)
            {
                summonerFight.RemoveHelper(monster.Id);
            }

            return;
        }

        if (brain.Boss is { } fight)
        {
            SendHelpersAway(fight);
        }
    }

    private void SendHelpersAway(BossFight fight)
    {
        foreach (var helperId in fight.HelperIds.ToArray())
        {
            fight.RemoveHelper(helperId);
            if (_byId.TryGetValue(helperId, out var helper))
            {
                SendSummonAway(helper);
            }
        }
    }

    /// <summary>
    /// Marca o ajudante para sumir: sem alvo, voltando (não ataca nem pode ser
    /// atacado) e na fila de sumiço, que esvazia fora dos laços sobre as
    /// entidades (<see cref="FlushSummonDespawns"/>). PROVISÓRIO: ajudante não
    /// volta ao ponto (docs/design/2026-12-02-valores-provisorios-chefes.md).
    /// </summary>
    private void SendSummonAway(Entity helper)
    {
        if (helper.Brain is not { IsSummon: true } brain)
        {
            return;
        }

        brain.State = MonsterState.Return;
        brain.LastAttackerId = null;
        helper.TargetId = null;
        if (!_pendingSummonDespawns.Contains(helper))
        {
            _pendingSummonDespawns.Add(helper);
        }
    }

    /// <summary>Tira da zona os ajudantes marcados para sumir, na ordem em que foram marcados.</summary>
    private void FlushSummonDespawns()
    {
        if (_pendingSummonDespawns.Count == 0)
        {
            return;
        }

        var pending = _pendingSummonDespawns.ToArray();
        _pendingSummonDespawns.Clear();
        foreach (var helper in pending)
        {
            if (_byId.TryGetValue(helper.Id, out var found) && ReferenceEquals(found, helper))
            {
                DespawnSummon(helper);
            }
        }
    }

    /// <summary>
    /// O ajudante some: sai da zona e dos setores, sem abate, sem missão e sem
    /// reaparecimento; quem o via recebe o <see cref="EntityDespawned"/> e quem
    /// o tinha como alvo fica sem alvo.
    /// </summary>
    private void DespawnSummon(Entity helper)
    {
        var brain = helper.Brain!;
        ClearEffects(helper, notify: false);
        _entities.Remove(helper);
        _byId.Remove(helper.Id);
        _sectors.Remove(helper.Id);
        brain.State = MonsterState.Dead;
        brain.Point.RemoveMember(helper.Id);

        if (brain.SummonerId is { } summonerId
            && _byId.TryGetValue(summonerId, out var summoner)
            && summoner.Brain?.Boss is { } fight)
        {
            fight.RemoveHelper(helper.Id);
        }

        var despawned = new EntityDespawned(helper.Id);
        foreach (var other in _entities)
        {
            if (other.TargetId == helper.Id)
            {
                other.TargetId = null;
            }

            if (other.HasSession && Sees(other, helper.X, helper.Y))
            {
                Send(other, despawned);
            }
        }
    }

    /// <summary>
    /// Quem recebe o crédito do <c>chefe</c> na morte de um chefe, uma vez
    /// cada: cada jogador da tabela de dano com dano &gt; 0 que ainda está na
    /// zona (vivo ou morto), na ordem da tabela, seguido dos elegíveis do
    /// abate que não estão na tabela, na ordem deles. Vale mesmo sem quem
    /// receba a experiência. PROVISÓRIO
    /// (docs/design/2026-12-02-valores-provisorios-chefes.md).
    /// </summary>
    private List<Entity> BossCreditOf(MonsterBrain brain, IReadOnlyList<Entity> eligible)
    {
        var credited = new List<Entity>();
        foreach (var (playerId, damage) in brain.Damage)
        {
            if (damage > 0
                && _byId.TryGetValue(playerId, out var player)
                && player.HasSession
                && player.Kind == EntityKind.Player
                && !credited.Contains(player))
            {
                credited.Add(player);
            }
        }

        foreach (var member in eligible)
        {
            if (!credited.Contains(member))
            {
                credited.Add(member);
            }
        }

        return credited;
    }
}
