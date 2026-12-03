using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Skills de monstro usadas pela IA (tarefa 8.3, ver <c>docs/tecnico/monstros.md</c>):
/// na vez de atacar, a primeira skill da lista com recarga vencida, alvo no
/// alcance e com visão; senão o ataque básico. Sem rede: o tempo vem do
/// <see cref="FakeClock"/>, o dano é fixo no meio da variação e o sorteio do
/// comportamento devolve sempre o menor valor.
/// </summary>
public class MonsterSkillTests
{
    private const string ZoneId = "zona-de-monstros";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    /// <summary>Skill de monstro de teste: dano físico num inimigo, sem mana.</summary>
    private static SkillData DamageSkill(string id, int cooldownMs, int rangeTiles, int power = 5) =>
        new(
            id,
            id,
            "Skill de monstro de teste.",
            null,
            1,
            0,
            cooldownMs,
            rangeTiles,
            SkillTargetType.Enemy,
            0,
            [new SkillEffectData(SkillEffectType.Damage, AttackType.Physical, power, 0)]);

    /// <summary>Monstro agressivo de teste que percebe a 5 tiles e ataca a cada 1000 ms, com as skills dadas.</summary>
    private static MonsterData Caster(int range, params string[] skills) =>
        MonsterTestWorld.Monster("acolito", MonsterBehavior.Aggressive, perception: 5, range: range, interval: 1000)
            with { Skills = skills };

    private Zone Create(MonsterData monster, IReadOnlyList<SkillData> skills, int level = 1, int chase = 10, int x = 20, int y = 10)
    {
        var data = new GameData(TestGameData.Real.Classes, [monster with { ChaseRadiusTiles = chase }], skills: skills);
        return Zone.FromMap(
            ZoneId,
            MonsterTestWorld.Map(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(x, y, monster.Id, level: level)]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: data,
            behaviorRandom: new FixedCombatRandom(0));
    }

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    private void AdvanceFor(Zone zone, int milliseconds)
    {
        for (var t = 0; t < milliseconds; t += Tick)
        {
            Advance(zone);
        }
    }

    private void AdvanceUntil(Zone zone, Func<bool> condition, int maxMilliseconds = 20000)
    {
        for (var t = 0; t < maxMilliseconds && !condition(); t += Tick)
        {
            Advance(zone);
        }

        Assert.True(condition(), "A condição não aconteceu no tempo esperado.");
    }

    private SkillUsed[] SkillsFrom(int casterId, long sessionId = 1) =>
        _sessions.SentTo(sessionId).OfType<SkillUsed>().Where(s => s.CasterId == casterId).ToArray();

    private EntityDamaged[] DamageFrom(int attackerId, long sessionId = 1) =>
        _sessions.SentTo(sessionId).OfType<EntityDamaged>().Where(d => d.AttackerId == attackerId).ToArray();

    private static MonsterInfo Monster(Zone zone, int entityId)
    {
        Assert.True(zone.TryGetMonster(entityId, out var info));
        return info;
    }

    [Fact]
    public void Skill_TargetInRangeWithSight_IsUsedInsteadOfTheBasicAttack()
    {
        var zone = Create(Caster(5, "golpe"), [DamageSkill("golpe", 3000, 5)]);
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        Advance(zone);

        var used = Assert.Single(SkillsFrom(monster));
        Assert.Equal(new SkillUsed(monster, "golpe", ana, 24, 10), used);
        var hit = Assert.Single(DamageFrom(monster));
        Assert.Equal(ana, hit.TargetId);
        Assert.Contains(1L, zone.DamagedSessions);
        Assert.True(zone.TryGetEntity(1, out var player));
        Assert.True(player.InCombat);
        Assert.Equal(MonsterState.Chase, Monster(zone, monster).State);
    }

    [Fact]
    public void Skill_OutOfItsRange_FallsBackToTheBasicAttack()
    {
        var zone = Create(Caster(5, "golpe"), [DamageSkill("golpe", 3000, 2)]);
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        Advance(zone);

        Assert.Empty(SkillsFrom(monster));
        var hit = Assert.Single(DamageFrom(monster));
        // Ataque básico 20 contra defesa física 10 do DK nível 1: dano 10.
        Assert.Equal((ana, 10), (hit.TargetId, hit.Damage));
    }

    [Fact]
    public void Skill_OutOfRangeAndNoBasicReach_DoesNothingAndChases()
    {
        var zone = Create(Caster(1, "golpe"), [DamageSkill("golpe", 3000, 2)]);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        Advance(zone);

        // A 4 tiles (depois de um passo, 3): nem a skill (alcance 2) nem o básico (alcance 1).
        Assert.Empty(SkillsFrom(monster));
        Assert.Empty(DamageFrom(monster));

        AdvanceUntil(zone, () => SkillsFrom(monster).Length > 0);
        Assert.True(TileDistance.Chebyshev(Monster(zone, monster).X, Monster(zone, monster).Y, 24, 10) <= 2);
    }

    [Fact]
    public void Skill_RespectsTheCooldown_AndTheBasicAttackFillsTheTurnsBetween()
    {
        var zone = Create(Caster(5, "golpe"), [DamageSkill("golpe", 3000, 5)]);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        // t = 50: skill; a vez seguinte é em 1050 e a recarga vence em 3050.
        Advance(zone);
        Assert.Single(SkillsFrom(monster));
        Assert.Single(DamageFrom(monster));

        AdvanceFor(zone, 950);
        Assert.Single(DamageFrom(monster));

        // t = 1050 e 2050: ataques básicos (a skill está em recarga).
        Advance(zone);
        Assert.Equal((1, 2), (SkillsFrom(monster).Length, DamageFrom(monster).Length));
        AdvanceFor(zone, 1000);
        Assert.Equal((1, 3), (SkillsFrom(monster).Length, DamageFrom(monster).Length));

        // t = 3050: a recarga venceu, a skill volta.
        AdvanceFor(zone, 950);
        Assert.Equal((1, 3), (SkillsFrom(monster).Length, DamageFrom(monster).Length));
        Advance(zone);
        Assert.Equal((2, 4), (SkillsFrom(monster).Length, DamageFrom(monster).Length));
    }

    [Fact]
    public void AreaAndSelfSkills_AreSkippedByTheGenericAi_AndTheBasicAttackComesOut()
    {
        var area = new SkillData(
            "chuva", "chuva", "Área de teste.", null, 1, 0, 0, 5, SkillTargetType.GroundArea, 1,
            [new SkillEffectData(SkillEffectType.Damage, AttackType.Magic, 5, 0)]);
        var self = new SkillData(
            "furia", "furia", "Buff de teste.", null, 1, 0, 0, 0, SkillTargetType.Self, 0,
            [new SkillEffectData(SkillEffectType.Buff, Stat: ModifiedStat.AttackIntervalMs, Mode: StatModifierMode.Percent, Value: -30, DurationMs: 5000)]);
        var zone = Create(Caster(5, "chuva", "furia"), [area, self]);
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        Advance(zone);

        // Monstro montado à mão (a carga recusa área e próprio em monstro comum): a IA genérica pula as duas.
        Assert.Empty(SkillsFrom(monster));
        Assert.Empty(zone.GetEffects(monster));
        var hit = Assert.Single(DamageFrom(monster));
        Assert.Equal((ana, 10), (hit.TargetId, hit.Damage));
    }

    [Fact]
    public void Skills_AreTriedInListOrder()
    {
        var zone = Create(
            Caster(5, "primeira", "segunda"),
            [DamageSkill("segunda", 10000, 5), DamageSkill("primeira", 10000, 5)]);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        Advance(zone);
        AdvanceFor(zone, 1000);
        AdvanceFor(zone, 1000);

        // Primeira, depois segunda (a primeira em recarga), depois o básico (as duas em recarga).
        Assert.Equal(["primeira", "segunda"], SkillsFrom(monster).Select(s => s.SkillId));
        Assert.Equal(3, DamageFrom(monster).Length);
    }

    [Fact]
    public void RealAcolyte_OpensWithTheMarkThenTheSpearThenTheBasicAttack()
    {
        Assert.True(TestGameData.Real.TryGetMonster("acolito-do-culto", out var acolyte));
        var data = new GameData(TestGameData.Real.Classes, [acolyte], skills: TestGameData.Real.Skills);
        var zone = Zone.FromMap(
            ZoneId,
            MonsterTestWorld.Map(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, acolyte.Id, level: 7)]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: data,
            behaviorRandom: new FixedCombatRandom(0));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 23, 10, MonsterTestWorld.Combatant("dk", level: 10));
        Assert.True(zone.TryGetStats(ana, out var before));

        // Vez 1: a Marca da fraqueza (debuff de ataque físico e mágico).
        Advance(zone);
        Assert.Equal(["marca-da-fraqueza"], SkillsFrom(monster).Select(s => s.SkillId));
        Assert.Contains(new EffectApplied(ana, "marca-da-fraqueza", 0, true, 8000), _sessions.SentTo(1));
        Assert.Contains(new EffectApplied(ana, "marca-da-fraqueza", 1, true, 8000), _sessions.SentTo(1));
        Assert.True(zone.TryGetStats(ana, out var weakened));
        Assert.True(weakened.PhysicalAttack < before.PhysicalAttack);
        Assert.True(weakened.MagicAttack < before.MagicAttack);
        Assert.Equal(before.MaxHp, weakened.MaxHp);
        Assert.Contains(1L, zone.StatusChangedSessions);
        Assert.Empty(DamageFrom(monster));
        Assert.Equal(2, zone.GetEffects(ana).Count);

        // Vez 2: a Lança de cinza (dano mágico).
        AdvanceFor(zone, 2000);
        Assert.Equal(["marca-da-fraqueza", "lanca-de-cinza"], SkillsFrom(monster).Select(s => s.SkillId));
        Assert.Single(DamageFrom(monster));

        // Vez 3: as duas em recarga, ataque básico mágico.
        AdvanceFor(zone, 2000);
        Assert.Equal(2, SkillsFrom(monster).Length);
        Assert.Equal(2, DamageFrom(monster).Length);
    }

    [Fact]
    public void LethalSkill_KillsThePlayerTheNormalWay_AndSkipsTheRemainingEffects()
    {
        var fatal = DamageSkill("golpe-fatal", 3000, 5, power: 100000) with
        {
            Effects =
            [
                new SkillEffectData(SkillEffectType.Damage, AttackType.Physical, 100000, 0),
                new SkillEffectData(SkillEffectType.Debuff, Stat: ModifiedStat.PhysicalAttack, Mode: StatModifierMode.Percent, Value: -20, DurationMs: 8000),
            ],
        };
        var zone = Create(Caster(5, "golpe-fatal"), [fatal]);
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        Advance(zone);

        Assert.Single(SkillsFrom(monster));
        Assert.Contains(new EntityDied(ana), _sessions.SentTo(1));
        Assert.Equal([1L], zone.Deaths);
        Assert.Contains(1L, zone.DamagedSessions);
        Assert.Empty(zone.GetEffects(ana));
        Assert.DoesNotContain(_sessions.SentTo(1), m => m is EffectApplied);
        Assert.NotEqual(MonsterState.Chase, Monster(zone, monster).State);
    }

    [Fact]
    public void ReturningMonster_DoesNotUseSkills()
    {
        var monsterData = MonsterTestWorld.Monster("acolito", MonsterBehavior.Aggressive, perception: 2, range: 1, interval: 1000)
            with { Skills = ["longe"] };
        var zone = Create(monsterData, [DamageSkill("longe", 0, 20, power: 1)], chase: 4, x: 10, y: 10);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 11, 10, MonsterTestWorld.Combatant("dk"));

        Advance(zone);
        Assert.Single(SkillsFrom(monster));
        zone.SetIntent(1, Direction.East);

        AdvanceUntil(zone, () => Monster(zone, monster).State == MonsterState.Return);
        zone.SetIntent(1, Direction.None);
        var usedBeforeReturn = SkillsFrom(monster).Length;

        var returningMs = 0;
        while (Monster(zone, monster).State == MonsterState.Return && returningMs < 10000)
        {
            Advance(zone);
            returningMs += Tick;
        }

        Assert.True(returningMs >= 1000, "A volta foi curta demais para o teste valer.");
        Assert.Equal(usedBeforeReturn, SkillsFrom(monster).Length);
    }
}
