using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Uso de skills na zona, sem rede, com as skills de teste
/// (<see cref="TestSkills"/>): o tempo vem do <see cref="FakeClock"/>, a rede é
/// um <see cref="RecordingSessionControl"/> e o sorteio é fixo no meio da
/// variação (dano = base). Classes reais no nível 1: DK com ataque físico 12,
/// vida 120 e mana 30; Mago com ataque mágico 16, defesa física 4 e mana 80;
/// Healer com ataque mágico 10 e mana 70.
/// </summary>
public class SkillTests
{
    private const string ZoneId = "zona-de-skills";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    /// <summary>Criatura de teste: vida 100, ataque físico 20, defesa física 2 e mágica 1.</summary>
    private static readonly CharacterStats CreatureStats = new(100, 1, 20, 0, 2, 1, 2000, 1, 0, 0);

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private Zone CreateZone(ZoneGrid? grid = null, int entryX = 5, int entryY = 5, bool isSafe = false, string id = ZoneId) =>
        new(id, grid ?? Open(60, 20), entryX, entryY, _clock, _sessions, ids: _ids, isSafe: isSafe, random: new FixedCombatRandom(10));

    /// <summary>Zona com um monstro de ponto (IA) em (20, 10).</summary>
    private Zone CreateMonsterZone(MonsterData monster) =>
        Zone.FromMap(
            ZoneId,
            MonsterTestWorld.Map(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, monster.Id)]),
            _clock,
            _sessions,
            ids: _ids,
            random: new FixedCombatRandom(10),
            gameData: MonsterTestWorld.Data(monster),
            behaviorRandom: new FixedCombatRandom(0));

    /// <summary>Jogador da classe que já aprendeu todas as skills de teste dela (salvo <paramref name="learned"/>).</summary>
    private static PlayerCombatant Combatant(
        string classId, int level = 1, int? hp = null, int? mp = null, string[]? learned = null)
    {
        Assert.True(TestSkills.Data.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, level);
        return new PlayerCombatant(
            level,
            stats,
            Vitals.FromStats(stats, hp, mp),
            cls.BasicAttack,
            cls.Id,
            LearnedSkills: learned ?? AllOfClass(cls.Id));
    }

    /// <summary>Ids de todas as skills de teste da classe.</summary>
    private static string[] AllOfClass(string classId) =>
        TestSkills.Data.Skills.Where(s => s.ClassId == classId).Select(s => s.Id).ToArray();

    private static SkillData? Skill(string id) => TestSkills.Data.TryGetSkill(id, out var skill) ? skill : null;

    private static void Use(Zone zone, long sessionId, string skillId, int targetId = 0) =>
        zone.UseSkill(sessionId, Skill(skillId), skillId, targetId);

    private static void UseAt(Zone zone, long sessionId, string skillId, int x, int y) =>
        zone.UseSkillAtPoint(sessionId, Skill(skillId), skillId, x, y);

    private int AddCreature(Zone zone, int x, int y, EntityKind kind = EntityKind.Monster, int hp = 100) =>
        zone.AddCreature(kind, kind == EntityKind.Monster ? "Javali" : "Ferreira", 3, x, y, CreatureStats with { MaxHp = hp });

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    private SkillRejectReason[] Rejections(long sessionId) => Sent<SkillRejected>(sessionId).Select(r => r.Reason).ToArray();

    private static ZoneEntityInfo ById(Zone zone, int entityId)
    {
        Assert.True(zone.TryGetEntityById(entityId, out var info));
        return info;
    }

    private static ZoneEntityInfo BySession(Zone zone, long sessionId)
    {
        Assert.True(zone.TryGetEntity(sessionId, out var info));
        return info;
    }

    private static CharacterStats StatsOf(Zone zone, int entityId)
    {
        Assert.True(zone.TryGetStats(entityId, out var stats));
        return stats;
    }

    /// <summary>Pede, roda um passo e devolve a recusa que chegou (ou nenhuma).</summary>
    private SkillRejectReason? Try(Zone zone, long sessionId, Action request)
    {
        var before = Rejections(sessionId).Length;
        request();
        zone.Step();
        var after = Rejections(sessionId);
        return after.Length > before ? after[^1] : null;
    }

    // Dano

    [Fact]
    public void Damage_UsesPowerPlusAttackMinusDefense_AndSendsSkillUsedThenDamage()
    {
        var zone = CreateZone();
        var combat = Combatant("dk");
        var ana = zone.Join(1, "Ana", combat);
        var javali = AddCreature(zone, 6, 5);
        _sessions.Sends.Clear();

        Use(zone, 1, "golpe-teste", javali);
        Assert.Empty(_sessions.Sends); // só enfileira; o passo trata
        zone.Step();

        // 5 + 12 − 2 = 15.
        Assert.Equal(
            new IServerMessage[] { new SkillUsed(ana, "golpe-teste", javali, 6, 5), new EntityDamaged(ana, javali, 15, 850) },
            _sessions.SentTo(1));
        Assert.Equal(85, ById(zone, javali).CurrentHp);
        Assert.Equal(20, combat.Vitals.CurrentMp);
        Assert.Equal(TimeSpan.FromMilliseconds(3000), zone.GetCooldownEnd(1, "golpe-teste"));
    }

    [Fact]
    public void Damage_ReachesWhoSeesTheTargetButNotFarSessions()
    {
        var zone = CreateZone();
        var ana = zone.Join(1, "Ana", Combatant("dk"));
        zone.JoinAt(2, "Brann", 10, 10, Combatant("dk"));
        zone.JoinAt(3, "Cael", 55, 10, Combatant("dk"));
        var javali = AddCreature(zone, 6, 5);
        _sessions.Sends.Clear();

        Use(zone, 1, "golpe-teste", javali);
        zone.Step();

        Assert.Equal([new SkillUsed(ana, "golpe-teste", javali, 6, 5)], Sent<SkillUsed>(2));
        Assert.Equal([new EntityDamaged(ana, javali, 15, 850)], Sent<EntityDamaged>(2));
        Assert.Empty(_sessions.SentTo(3));
    }

    [Fact]
    public void MonsterKilledBySkill_GivesTheKillToTheCaster()
    {
        var zone = CreateMonsterZone(MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive, hp: 2));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 22, 10, Combatant("mago"));

        // Fraqueza: dano 3 − 1 = 2 mata; o debuff seguinte não se aplica ao morto.
        Use(zone, 1, "fraqueza-teste", monster);
        zone.Step();

        Assert.Equal(new MonsterKill(1, ana, monster, "lobo", 1, 10), Assert.Single(zone.Kills));
        Assert.Empty(Sent<EffectApplied>(1));
        Assert.Empty(zone.MonsterIds);
        Assert.Empty(zone.GetEffects(monster));
    }

    // Área

    [Fact]
    public void Area_HitsEveryLivingMonsterInRadiusAndSightOnly()
    {
        // Paredes em (9,5) e (8,4): a quina corta a visão do centro (8,5) para (9,4).
        var grid = ZoneGrid.FromRows(
        [
            "....................",
            "....................",
            "....................",
            "....................",
            "........#...........",
            ".........#..........",
            "....................",
            "....................",
        ]);
        var zone = CreateZone(grid, entryX: 5, entryY: 5);
        var combat = Combatant("mago");
        var ana = zone.Join(1, "Ana", combat);
        var centro = AddCreature(zone, 8, 5);
        var diagonal = AddCreature(zone, 9, 6);
        var acima = AddCreature(zone, 7, 4);
        var atrasDaQuina = AddCreature(zone, 9, 4);
        var foraDoRaio = AddCreature(zone, 10, 5);
        var npc = AddCreature(zone, 8, 6, EntityKind.Npc);
        zone.JoinAt(2, "Brann", 7, 5, Combatant("dk"));
        _sessions.Sends.Clear();

        UseAt(zone, 1, "area-teste", 8, 5);
        zone.Step();

        // 16 − 1 = 15 em cada monstro atingido, na ordem das entidades.
        Assert.Equal(new SkillUsed(ana, "area-teste", 0, 8, 5), _sessions.SentTo(1)[0]);
        Assert.Equal([centro, diagonal, acima], Sent<EntityDamaged>(1).Select(d => d.TargetId));
        Assert.All(Sent<EntityDamaged>(1), d => Assert.Equal(15, d.Damage));
        Assert.Equal(100, ById(zone, atrasDaQuina).CurrentHp);
        Assert.Equal(100, ById(zone, foraDoRaio).CurrentHp);
        Assert.Equal(100, ById(zone, npc).CurrentHp);
        Assert.Equal(120, BySession(zone, 2).CurrentHp);
        Assert.Equal(60, combat.Vitals.CurrentMp);
    }

    [Fact]
    public void Area_WithNobodyInside_StillCostsAndPutsCasterInCombat()
    {
        var zone = CreateZone();
        var combat = Combatant("mago");
        zone.Join(1, "Ana", combat);

        UseAt(zone, 1, "area-teste", 9, 9);
        zone.Step();

        Assert.Empty(Rejections(1));
        Assert.Single(Sent<SkillUsed>(1));
        Assert.Equal(60, combat.Vitals.CurrentMp);
        Assert.Equal(TimeSpan.FromMilliseconds(2000), zone.GetCooldownEnd(1, "area-teste"));
        Assert.True(BySession(zone, 1).InCombat);
    }

    // Cura

    [Fact]
    public void Heal_AddsPowerPlusMagicAttackUpToTheMax_AndSendsEntityHealed()
    {
        var zone = CreateZone();
        var mia = zone.Join(1, "Mia", Combatant("healer"));
        var brann = zone.JoinAt(2, "Brann", 7, 5, Combatant("dk", hp: 90));
        zone.JoinAt(3, "Cael", 55, 5, Combatant("dk"));
        _sessions.Sends.Clear();

        // 10 + 10 = 20: 90 → 110 (917 milésimos de 120).
        Use(zone, 1, "cura-teste", brann);
        zone.Step();

        var healed = new EntityHealed(mia, brann, 20, 917);
        Assert.Equal([healed], Sent<EntityHealed>(1));
        Assert.Equal([healed], Sent<EntityHealed>(2));
        Assert.Empty(Sent<EntityHealed>(3));
        Assert.Equal(110, BySession(zone, 2).CurrentHp);

        // Perto do máximo: só o que falta.
        Use(zone, 1, "cura-teste", brann);
        Advance(zone, 1000);
        Assert.Equal([20, 10], Sent<EntityHealed>(2).Select(h => h.Amount));
        Assert.Equal(120, BySession(zone, 2).CurrentHp);
    }

    [Fact]
    public void Heal_OnSelfWorksWithOwnId()
    {
        var zone = CreateZone();
        var mia = zone.Join(1, "Mia", Combatant("healer", hp: 40));

        Use(zone, 1, "cura-teste", mia);
        zone.Step();

        Assert.Equal(60, BySession(zone, 1).CurrentHp);
        Assert.Equal(new SkillUsed(mia, "cura-teste", mia, 5, 5), Assert.Single(Sent<SkillUsed>(1)));
    }

    [Fact]
    public void HealingAPlayerInCombat_PutsTheHealerInCombat()
    {
        var zone = CreateZone();
        zone.Join(1, "Mia", Combatant("healer"));
        var brann = zone.JoinAt(2, "Brann", 7, 5, Combatant("dk", hp: 50));

        Use(zone, 1, "cura-teste", brann);
        zone.Step();
        Assert.False(BySession(zone, 1).InCombat);

        zone.SetInCombat(2, true);
        Advance(zone, 1000);
        Use(zone, 1, "cura-teste", brann);
        zone.Step();

        Assert.True(BySession(zone, 1).InCombat);
    }

    [Fact]
    public void HealAndBuff_WorkInSafeZone_ButOffensiveSkillsAreRefused()
    {
        var zone = CreateZone(isSafe: true);
        zone.Join(1, "Ana", Combatant("dk"));
        zone.JoinAt(2, "Mia", 6, 5, Combatant("healer", hp: 40));
        zone.JoinAt(3, "Lia", 4, 5, Combatant("mago"));
        var javali = AddCreature(zone, 6, 6);

        Assert.Equal(SkillRejectReason.SafeZone, Try(zone, 1, () => Use(zone, 1, "golpe-teste", javali)));
        Assert.Equal(SkillRejectReason.SafeZone, Try(zone, 3, () => UseAt(zone, 3, "area-teste", 6, 6)));
        Assert.Null(Try(zone, 2, () => Use(zone, 2, "cura-teste", BySession(zone, 2).EntityId)));
        Assert.Null(Try(zone, 1, () => Use(zone, 1, "forca-teste")));

        Assert.Equal(60, BySession(zone, 2).CurrentHp);
        Assert.Equal(20, StatsOf(zone, BySession(zone, 1).EntityId).PhysicalAttack);
        Assert.Equal(100, ById(zone, javali).CurrentHp);
    }

    // Buff e debuff

    [Fact]
    public void Buff_ChangesEffectiveStatsWhileItLasts_AndExpiresWithEffectRemoved()
    {
        var zone = CreateZone();
        var combat = Combatant("dk");
        var ana = zone.Join(1, "Ana", combat);
        zone.JoinAt(2, "Brann", 7, 5, Combatant("dk"));
        _sessions.Sends.Clear();

        Use(zone, 1, "forca-teste");
        zone.Step();

        // +8 de ataque físico e +50 % da vida máxima base (120 → 180).
        IServerMessage[] applied =
        [
            new EffectApplied(ana, "forca-teste", 0, false, 5000),
            new EffectApplied(ana, "forca-teste", 1, false, 5000),
        ];
        Assert.Equal(applied, Sent<EffectApplied>(1));
        Assert.Equal(applied, Sent<EffectApplied>(2));
        Assert.Equal((20, 180), (StatsOf(zone, ana).PhysicalAttack, StatsOf(zone, ana).MaxHp));
        Assert.Equal((120, 180), (combat.Vitals.CurrentHp, combat.Vitals.MaxHp));
        Assert.Equal(2, zone.GetEffects(ana).Count);
        Assert.False(BySession(zone, 1).InCombat);

        Advance(zone, 4999);
        Assert.Equal(20, StatsOf(zone, ana).PhysicalAttack);
        Assert.Empty(Sent<EffectRemoved>(1));

        Advance(zone, 1);
        IServerMessage[] removed = [new EffectRemoved(ana, "forca-teste", 0), new EffectRemoved(ana, "forca-teste", 1)];
        Assert.Equal(removed, Sent<EffectRemoved>(1));
        Assert.Equal(removed, Sent<EffectRemoved>(2));
        Assert.Equal((12, 120), (StatsOf(zone, ana).PhysicalAttack, StatsOf(zone, ana).MaxHp));
        Assert.Equal(120, combat.Vitals.MaxHp);
        Assert.Empty(zone.GetEffects(ana));
    }

    [Fact]
    public void Buff_LowersCurrentHpWhenTheMaxGoesBackDown()
    {
        var zone = CreateZone();
        var combat = Combatant("dk");
        zone.Join(1, "Ana", combat);
        zone.JoinAt(2, "Mia", 6, 5, Combatant("healer"));

        Use(zone, 1, "forca-teste");
        zone.Step();
        Use(zone, 2, "cura-teste", BySession(zone, 1).EntityId);
        Advance(zone);
        Assert.Equal((140, 180), (combat.Vitals.CurrentHp, combat.Vitals.MaxHp));

        Advance(zone, 5000);

        Assert.Equal((120, 120), (combat.Vitals.CurrentHp, combat.Vitals.MaxHp));
    }

    [Fact]
    public void SameEffectAgain_RenewsTheDurationWithoutStacking()
    {
        var zone = CreateZone();
        var ana = zone.Join(1, "Ana", Combatant("dk"));

        Use(zone, 1, "forca-teste");
        zone.Step();
        Use(zone, 1, "forca-teste");
        Advance(zone, 3000);

        Assert.Equal((20, 180), (StatsOf(zone, ana).PhysicalAttack, StatsOf(zone, ana).MaxHp));
        Assert.Equal(2, zone.GetEffects(ana).Count);
        Assert.All(zone.GetEffects(ana), e => Assert.Equal(TimeSpan.FromMilliseconds(8000), e.EndsAt));

        Advance(zone, 2000); // t = 5000: o primeiro uso venceria aqui
        Assert.Equal(20, StatsOf(zone, ana).PhysicalAttack);
        Assert.Empty(Sent<EffectRemoved>(1));

        Advance(zone, 3000); // t = 8000
        Assert.Equal(12, StatsOf(zone, ana).PhysicalAttack);
        Assert.Equal(2, Sent<EffectRemoved>(1).Length);
    }

    [Fact]
    public void DifferentEffects_AddUp()
    {
        var zone = CreateZone();
        var ana = zone.Join(1, "Ana", Combatant("dk"));
        zone.JoinAt(2, "Mia", 6, 5, Combatant("healer", level: 5));

        Use(zone, 1, "forca-teste");
        Use(zone, 2, "protecao-teste", ana);
        zone.Step();

        // Defesa física do DK nível 1: 10, +10.
        Assert.Equal((20, 20), (StatsOf(zone, ana).PhysicalAttack, StatsOf(zone, ana).PhysicalDefense));
        Assert.Equal(3, zone.GetEffects(ana).Count);
    }

    [Fact]
    public void Buff_RaisesTheBasicAttackDamage()
    {
        var zone = CreateZone();
        var ana = zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddCreature(zone, 6, 5);

        Use(zone, 1, "forca-teste");
        zone.SetTarget(1, javali);
        zone.Step();

        // A fase das skills vem antes dos ataques: 20 − 2 = 18.
        Assert.Equal(new EntityDamaged(ana, javali, 18, 820), Assert.Single(Sent<EntityDamaged>(1)));
    }

    [Fact]
    public void Debuff_LowersTheMonsterAttackAndTheDamageItDeals()
    {
        var zone = CreateMonsterZone(MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 21, 10, Combatant("mago"));

        Use(zone, 1, "fraqueza-teste", monster);
        zone.Step();

        // Dano 3 − 1 = 2; ataque 20 − 50 % = 10; o monstro reage e tira 10 − 4 = 6.
        Assert.Equal(10, StatsOf(zone, monster).PhysicalAttack);
        Assert.Equal(new EffectApplied(monster, "fraqueza-teste", 1, true, 3000), Assert.Single(Sent<EffectApplied>(1)));
        var damages = Sent<EntityDamaged>(1);
        Assert.Equal(new EntityDamaged(ana, monster, 2, 980), damages[0]);
        Assert.Equal((monster, ana, 6), (damages[1].AttackerId, damages[1].TargetId, damages[1].Damage));
        Assert.True(ById(zone, monster).InCombat);
        Assert.True(BySession(zone, 1).InCombat);
    }

    [Fact]
    public void Slow_MakesTheMonsterStepLonger()
    {
        var zone = CreateMonsterZone(MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive, step: 300));
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 23, 10, Combatant("mago"));

        Use(zone, 1, "lentidao-teste", monster);
        zone.Step();
        Advance(zone);

        // Passo de 300 ms com +100 %: 600 ms.
        var moved = Sent<EntityMoved>(1).First(m => m.EntityId == monster);
        Assert.Equal(600, moved.StepDurationMs);
    }

    [Fact]
    public void WithoutSlow_TheMonsterStepIsUnchanged()
    {
        var zone = CreateMonsterZone(MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive, step: 300));
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 23, 10, Combatant("mago"));

        Use(zone, 1, "fraqueza-teste", monster);
        zone.Step();
        Advance(zone);

        Assert.Equal(300, Sent<EntityMoved>(1).First(m => m.EntityId == monster).StepDurationMs);
    }

    // Morte

    [Fact]
    public void PlayerDeath_ClearsEffects_ButKeepsCooldowns()
    {
        var zone = CreateMonsterZone(MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive, attack: 500));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 21, 10, Combatant("dk"));

        Use(zone, 1, "forca-teste");
        Use(zone, 1, "golpe-teste", monster);
        zone.Step();

        Assert.Equal([1L], zone.Deaths);
        Assert.Empty(zone.GetEffects(ana));
        Assert.Equal(
            new IServerMessage[] { new EffectRemoved(ana, "forca-teste", 0), new EffectRemoved(ana, "forca-teste", 1) },
            Sent<EffectRemoved>(1));
        Assert.Equal((12, 120), (StatsOf(zone, ana).PhysicalAttack, StatsOf(zone, ana).MaxHp));
        Assert.Equal(TimeSpan.FromMilliseconds(3000), zone.GetCooldownEnd(1, "golpe-teste"));
    }

    [Fact]
    public void DeadPlayer_RequestsAreIgnoredWithoutAnswer()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk", hp: 0));
        var javali = AddCreature(zone, 6, 5);
        _sessions.Sends.Clear();

        Use(zone, 1, "golpe-teste", javali);
        Use(zone, 1, "forca-teste");
        Use(zone, 99, "forca-teste");
        zone.Step();

        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void PlayerWithoutCombatProfile_IsIgnored()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        _sessions.Sends.Clear();

        Use(zone, 1, "forca-teste");
        zone.Step();

        Assert.Empty(_sessions.Sends);
    }

    // Recusas

    [Fact]
    public void UnlockedButNotLearned_IsUnknownSkill_AndLearnedIsAccepted()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk", learned: []));
        zone.JoinAt(2, "Bo", 5, 6, Combatant("dk", learned: ["forca-teste"]));

        Assert.Equal(SkillRejectReason.UnknownSkill, Try(zone, 1, () => Use(zone, 1, "forca-teste")));
        Assert.Null(Try(zone, 2, () => Use(zone, 2, "forca-teste")));
        Assert.Single(Sent<SkillUsed>(2));
    }

    [Fact]
    public void UnknownSkill_IsRefused()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var mia = zone.JoinAt(2, "Mia", 6, 5, Combatant("healer", level: 4));
        var semClasse = new PlayerCombatant(1, Combatant("dk").Stats, Vitals.FromStats(Combatant("dk").Stats), Valdren.Shared.Combat.AttackType.Physical);
        zone.JoinAt(3, "Cael", 4, 5, semClasse);

        Assert.Equal(SkillRejectReason.UnknownSkill, Try(zone, 1, () => Use(zone, 1, "nao-existe")));
        Assert.Equal(SkillRejectReason.UnknownSkill, Try(zone, 1, () => Use(zone, 1, "cura-teste", mia)));
        Assert.Equal(SkillRejectReason.UnknownSkill, Try(zone, 2, () => Use(zone, 2, "protecao-teste", mia)));
        Assert.Equal(SkillRejectReason.UnknownSkill, Try(zone, 3, () => Use(zone, 3, "forca-teste")));
        Assert.Equal("nao-existe", Sent<SkillRejected>(1)[0].SkillId);
    }

    [Fact]
    public void InvalidTargets_AreRefused()
    {
        var grid = Open(60, 20);
        var zone = CreateZone(grid);
        var other = CreateZone(id: "outra-zona");
        var ana = zone.Join(1, "Ana", Combatant("dk"));
        var lia = zone.JoinAt(2, "Lia", 4, 5, Combatant("mago"));
        var mia = zone.JoinAt(3, "Mia", 6, 6, Combatant("healer"));
        var morto = zone.JoinAt(4, "Bo", 5, 6, Combatant("dk", hp: 0));
        var npc = AddCreature(zone, 6, 4, EntityKind.Npc);
        var javali = AddCreature(zone, 6, 5);
        var longe = AddCreature(zone, 55, 5);
        var deOutraZona = AddCreature(other, 6, 5);

        // Forma do pedido.
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 1, () => UseAt(zone, 1, "golpe-teste", 6, 5)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 2, () => Use(zone, 2, "area-teste", javali)));

        // Inimigo que não é monstro, longe, de outra zona ou inexistente.
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 1, () => Use(zone, 1, "golpe-teste", npc)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 1, () => Use(zone, 1, "golpe-teste", lia)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 1, () => Use(zone, 1, "golpe-teste", ana)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 2, () => Use(zone, 2, "lentidao-teste", longe)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 2, () => Use(zone, 2, "lentidao-teste", deOutraZona)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 2, () => Use(zone, 2, "lentidao-teste", 9999)));

        // Aliado que não é jogador vivo.
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 3, () => Use(zone, 3, "cura-teste", javali)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 3, () => Use(zone, 3, "cura-teste", npc)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 3, () => Use(zone, 3, "cura-teste", morto)));

        // Área fora da grade.
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 2, () => UseAt(zone, 2, "area-teste", -1, 5)));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 2, () => UseAt(zone, 2, "area-teste", 60, 5)));

        Assert.Equal(100, ById(zone, javali).CurrentHp);
    }

    [Fact]
    public void AreaOnBlockedTile_IsRefused()
    {
        var zone = CreateZone(ZoneGrid.FromRows(["..........", "......#...", ".........."]), entryX: 2, entryY: 1);
        zone.Join(1, "Lia", Combatant("mago"));

        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 1, () => UseAt(zone, 1, "area-teste", 6, 1)));
    }

    [Fact]
    public void Cooldown_RefusesUntilItEnds()
    {
        var zone = CreateZone();
        var combat = Combatant("dk");
        zone.Join(1, "Ana", combat);
        var javali = AddCreature(zone, 6, 5, hp: 1000);

        Use(zone, 1, "golpe-teste", javali);
        zone.Step();
        Use(zone, 1, "golpe-teste", javali);
        Advance(zone, 2999);
        Assert.Equal([SkillRejectReason.OnCooldown], Rejections(1));
        Assert.Equal(20, combat.Vitals.CurrentMp);

        Use(zone, 1, "golpe-teste", javali);
        Advance(zone, 1);

        Assert.Single(Rejections(1));
        Assert.Equal(2, Sent<SkillUsed>(1).Length);
        Assert.Equal(10, combat.Vitals.CurrentMp);
        Assert.Equal(TimeSpan.FromMilliseconds(6000), zone.GetCooldownEnd(1, "golpe-teste"));
    }

    [Fact]
    public void NotEnoughMana_IsRefusedWithoutStartingCooldown()
    {
        var zone = CreateZone();
        var combat = Combatant("dk", mp: 9);
        zone.Join(1, "Ana", combat);
        var javali = AddCreature(zone, 6, 5);

        Assert.Equal(SkillRejectReason.NotEnoughMana, Try(zone, 1, () => Use(zone, 1, "golpe-teste", javali)));
        Assert.Equal(9, combat.Vitals.CurrentMp);
        Assert.Null(zone.GetCooldownEnd(1, "golpe-teste"));
        Assert.Empty(Sent<SkillUsed>(1));

        // Com mana suficiente, vale.
        Assert.Null(Try(zone, 1, () => Use(zone, 1, "forca-teste")));
        Assert.Equal(4, combat.Vitals.CurrentMp);
    }

    [Fact]
    public void OutOfRange_IsRefused()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddCreature(zone, 7, 6);

        Assert.Equal(SkillRejectReason.OutOfRange, Try(zone, 1, () => Use(zone, 1, "golpe-teste", javali)));
        Assert.Equal(100, ById(zone, javali).CurrentHp);
    }

    [Fact]
    public void RangeIsChebyshev_DiagonalAtRangeIsAccepted()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddCreature(zone, 6, 6);

        Assert.Null(Try(zone, 1, () => Use(zone, 1, "golpe-teste", javali)));
    }

    [Fact]
    public void WithoutLineOfSight_IsRefused()
    {
        var grid = ZoneGrid.FromRows(
        [
            "............",
            "............",
            "....#.......",
            "............",
        ]);
        var zone = CreateZone(grid, entryX: 2, entryY: 2);
        zone.Join(1, "Lia", Combatant("mago"));
        var javali = AddCreature(zone, 7, 2);

        Assert.Equal(SkillRejectReason.NoLineOfSight, Try(zone, 1, () => Use(zone, 1, "lentidao-teste", javali)));
        Assert.Equal(SkillRejectReason.NoLineOfSight, Try(zone, 1, () => UseAt(zone, 1, "area-teste", 6, 2)));
        Assert.Empty(zone.GetEffects(javali));
    }

    [Fact]
    public void Rejection_GoesOnlyToWhoAskedAndSpendsNothing()
    {
        var zone = CreateZone();
        var combat = Combatant("dk");
        zone.Join(1, "Ana", combat);
        zone.JoinAt(2, "Brann", 6, 6, Combatant("dk"));
        var javali = AddCreature(zone, 8, 5);
        _sessions.Sends.Clear();

        Use(zone, 1, "golpe-teste", javali);
        zone.Step();

        Assert.Equal(
            new IServerMessage[] { new SkillRejected("golpe-teste", SkillRejectReason.OutOfRange) },
            _sessions.SentTo(1));
        Assert.Empty(_sessions.SentTo(2));
        Assert.Equal(30, combat.Vitals.CurrentMp);
        Assert.Null(zone.GetCooldownEnd(1, "golpe-teste"));
        Assert.False(BySession(zone, 1).InCombat);
        Assert.Empty(zone.StatusChangedSessions);
    }

    [Fact]
    public void Validation_FollowsTheDocumentedOrder()
    {
        // Zona segura vem antes da mana.
        var safe = CreateZone(isSafe: true, id: "segura");
        safe.Join(1, "Ana", Combatant("dk", mp: 0));
        var javali = AddCreature(safe, 9, 9);
        Assert.Equal(SkillRejectReason.SafeZone, Try(safe, 1, () => Use(safe, 1, "golpe-teste", javali)));

        // Skill desconhecida vem antes da forma do pedido.
        var zone = CreateZone();
        zone.Join(2, "Bo", Combatant("dk", mp: 10));
        var perto = AddCreature(zone, 6, 5);
        var longe = AddCreature(zone, 12, 5);
        Assert.Equal(SkillRejectReason.UnknownSkill, Try(zone, 2, () => UseAt(zone, 2, "area-teste", 6, 5)));

        // Recarga vem antes da mana: o primeiro uso gasta tudo.
        Assert.Null(Try(zone, 2, () => Use(zone, 2, "golpe-teste", perto)));
        Assert.Equal(SkillRejectReason.OnCooldown, Try(zone, 2, () => Use(zone, 2, "golpe-teste", perto)));

        // Mana vem antes do alvo; alvo vem antes do alcance.
        Advance(zone, 3000);
        Assert.Equal(SkillRejectReason.NotEnoughMana, Try(zone, 2, () => Use(zone, 2, "golpe-teste", 9999)));
        zone.JoinAt(3, "Cael", 4, 5, Combatant("dk"));
        Assert.Equal(SkillRejectReason.InvalidTarget, Try(zone, 3, () => Use(zone, 3, "golpe-teste", 9999)));
        Assert.Equal(SkillRejectReason.OutOfRange, Try(zone, 3, () => Use(zone, 3, "golpe-teste", longe)));
    }

    // Estado em combate

    [Fact]
    public void OffensiveSkill_PutsCasterAndTargetInCombat_ButBuffDoesNot()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddCreature(zone, 6, 5);

        Use(zone, 1, "forca-teste");
        zone.Step();
        Assert.False(BySession(zone, 1).InCombat);

        Use(zone, 1, "golpe-teste", javali);
        zone.Step();
        Assert.True(BySession(zone, 1).InCombat);
        Assert.True(ById(zone, javali).InCombat);
    }

    // Quem passa a ver

    [Fact]
    public void WhoStartsSeeing_ReceivesActiveEffectsAfterTheSpawn()
    {
        var zone = CreateZone();
        var ana = zone.Join(1, "Ana", Combatant("dk"));
        Use(zone, 1, "forca-teste");
        zone.Step();
        Advance(zone, 1000);

        zone.JoinAt(2, "Brann", 6, 5, Combatant("dk"));

        var toBrann = _sessions.SentTo(2);
        var spawned = Array.FindIndex(toBrann, m => m is EntitySpawned s && s.EntityId == ana);
        Assert.Equal(TestAppearance.Empty(ana), toBrann[spawned + 1]);
        Assert.Equal(new EffectApplied(ana, "forca-teste", 0, false, 4000), toBrann[spawned + 2]);
        Assert.Equal(new EffectApplied(ana, "forca-teste", 1, false, 4000), toBrann[spawned + 3]);
    }

    // Subida de nível

    [Fact]
    public void LevelUp_KeepsActiveEffectsOnTopOfTheNewBase()
    {
        var zone = CreateZone();
        var combat = Combatant("dk");
        var ana = zone.Join(1, "Ana", combat);
        Use(zone, 1, "forca-teste");
        zone.Step();

        Assert.True(TestSkills.Data.TryGetClass("dk", out var dk));
        var level2 = StatCalculator.Compute(dk, 2);
        Assert.True(zone.SetPlayerProgress(1, 2, level2, out var effective));

        Assert.Equal(level2.PhysicalAttack + 8, effective.PhysicalAttack);
        Assert.Equal(level2.MaxHp + (level2.MaxHp / 2), effective.MaxHp);
        Assert.Equal(effective, StatsOf(zone, ana));
        Assert.Equal(effective.MaxHp, combat.Vitals.MaxHp);
    }

    // Troca de zona

    [Fact]
    public void ZoneChange_KeepsEffectsAndCooldownsWithTheRemainingTime()
    {
        var a = new Zone("a", Open(10, 5), 7, 2, _clock, _sessions, ids: _ids, exits: [new ZoneExit(9, 0, 1, 5, "b", 1, 2)], random: new FixedCombatRandom(10));
        var b = new Zone("b", Open(10, 5), 5, 2, _clock, _sessions, ids: _ids, random: new FixedCombatRandom(10));
        var world = new GameWorld([a, b], "a", TextWriter.Null);
        var mia = world.Join(1, "Mia", Combatant("healer", level: 5));

        world.UseSkill(1, Skill("protecao-teste"), "protecao-teste", mia);
        world.UseSkill(1, Skill("cura-teste"), "cura-teste", mia);
        world.SetIntent(1, Direction.East);
        for (var i = 0; i < 3; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(250));
            world.Step();
        }

        // Usadas em t = 250: proteção até 2250, recarga da cura até 1250.
        Assert.True(b.HasSession(1));
        var effect = Assert.Single(b.GetEffects(mia));
        Assert.Equal(("protecao-teste", 0, TimeSpan.FromMilliseconds(2250)), (effect.SkillId, effect.EffectIndex, effect.EndsAt));
        Assert.Equal(TimeSpan.FromMilliseconds(1250), b.GetCooldownEnd(1, "cura-teste"));
        Assert.Equal(14 + 10, StatsOf(b, mia).PhysicalDefense);
        Assert.True(b.TryGetTransferState(1, out var combat, out _));
        Assert.Equal(14, combat!.Stats.PhysicalDefense); // o perfil leva a base

        var toMia = _sessions.SentTo(1);
        var change = Array.FindIndex(toMia, m => m is ZoneChange);
        Assert.Contains(new EffectApplied(mia, "protecao-teste", 0, false, 1500), toMia[change..]);

        world.UseSkill(1, Skill("cura-teste"), "cura-teste", mia);
        _clock.Advance(TimeSpan.FromMilliseconds(250));
        world.Step();
        Assert.Equal(SkillRejectReason.OnCooldown, Sent<SkillRejected>(1).Single().Reason);

        _clock.Advance(TimeSpan.FromMilliseconds(1250));
        world.Step();
        Assert.Empty(b.GetEffects(mia));
        Assert.Equal(14, StatsOf(b, mia).PhysicalDefense);
    }

    // Passo do ciclo: PlayerStatus

    [Fact]
    public void GameStep_SendsPlayerStatusWithEffectiveStatsAndMana()
    {
        var commands = new CommandQueue();
        var accounts = new FakeAccountAuthenticator(commands);
        var characters = new FakeCharacterRequests(commands);
        var gate = new HandshakeGate(_clock, _sessions, accounts, characters);
        var zone = new Zone("campo", Open(30, 20), 2, 2, _clock, _sessions, ids: _ids, random: new FixedCombatRandom(10));
        var world = new GameWorld([zone], "campo", TextWriter.Null);
        var step = new GameStep(commands, gate, world, new RecordingSnapshotSink(), _clock, TestSkills.Data, _sessions);

        void Send(IMessage message) => Assert.True(commands.TryWrite(IncomingCommand.Received(1, message)));
        void Run(int ms = Tick)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(ms));
            step.Run();
        }

        characters.Seed(accounts.IdOf("Ana"), "Ana", "campo", 5, 5, learnedSkills: AllOfClass("dk"));
        Assert.True(commands.TryWrite(IncomingCommand.Connected(1)));
        Send(new ClientHello(Protocol.Version));
        Send(new LoginRequest("Ana", FakeAccountAuthenticator.GoodPassword));
        Run();
        Send(new EnterWorldRequest("Ana"));
        Run();
        Assert.True(zone.HasSession(1));

        Send(new UseSkill("forca-teste", 0));
        Run();
        var status = _sessions.SentTo(1).OfType<PlayerStatus>().Last();
        Assert.Equal((20, 180, 120, 25), (status.PhysicalAttack, status.MaxHp, status.CurrentHp, status.CurrentMp));
        Assert.True(step.Online.TryGet(1, out var online));
        Assert.Equal(20, online.Stats.PhysicalAttack);

        Run(5000);
        status = _sessions.SentTo(1).OfType<PlayerStatus>().Last();
        Assert.Equal((12, 120), (status.PhysicalAttack, status.MaxHp));
        Assert.Equal(12, online.Stats.PhysicalAttack);

        Send(new UseSkill("nao-existe", 0));
        Send(new UseSkillAtPoint("golpe-teste", 3, 3));
        Run();
        Assert.Equal(
            [new SkillRejected("nao-existe", SkillRejectReason.UnknownSkill), new SkillRejected("golpe-teste", SkillRejectReason.InvalidTarget)],
            Sent<SkillRejected>(1));
    }
}
