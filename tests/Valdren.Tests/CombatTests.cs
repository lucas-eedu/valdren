using Valdren.Server.World;
using Valdren.Shared.Combat;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Escolha de alvo e ataque básico na zona, sem rede: o tempo vem do
/// <see cref="FakeClock"/>, a rede é um <see cref="RecordingSessionControl"/>
/// e o sorteio é fixo no meio da variação (dano = base).
/// </summary>
public class CombatTests
{
    private const string ZoneId = "zona-de-combate";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    /// <summary>Monstro de teste: vida 100, defesa física 2 e mágica 1 (o DK nível 1 tira 10, o Mago 15).</summary>
    private static readonly CharacterStats MonsterStats = new(100, 10, 5, 5, 2, 1, 2000, 1, 0, 0);

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private Zone CreateZone(ZoneGrid? grid = null, int entryX = 5, int entryY = 5, bool isSafe = false, IReadOnlyList<ZoneExit>? exits = null, string id = ZoneId) =>
        new(id, grid ?? Open(60, 20), entryX, entryY, _clock, _sessions, ids: _ids, exits: exits, isSafe: isSafe, random: new FixedCombatRandom(10));

    private static PlayerCombatant Combatant(string classId, int level = 1, int? hp = null)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, level);
        return new PlayerCombatant(level, stats, Vitals.FromStats(stats, hp), cls.BasicAttack);
    }

    private int AddMonster(Zone zone, int x, int y, int maxHp = 100, int level = 3) =>
        zone.AddCreature(EntityKind.Monster, "Javali", level, x, y, MonsterStats with { MaxHp = maxHp });

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    private EntityDamaged[] DamageTo(long sessionId) => _sessions.SentTo(sessionId).OfType<EntityDamaged>().ToArray();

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

    // Ritmo

    [Fact]
    public void Attack_StartsAtOnceAndFollowsClassInterval()
    {
        // DK: intervalo de 1500 ms, alcance 3 (#229).
        var zone = CreateZone();
        var ana = zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5, maxHp: 1000);

        zone.SetTarget(1, javali);
        var attacks = new List<int>();
        for (var t = 0; t <= 3200; t += Tick)
        {
            var before = DamageTo(1).Length;
            if (t == 0)
            {
                zone.Step();
            }
            else
            {
                Advance(zone);
            }

            if (DamageTo(1).Length > before)
            {
                attacks.Add(t);
            }
        }

        Assert.Equal([0, 1500, 3000], attacks);
        Assert.All(DamageTo(1), d => Assert.Equal((ana, javali, 10), (d.AttackerId, d.TargetId, d.Damage)));
        Assert.Equal(1000 - 30, ById(zone, javali).CurrentHp);
    }

    [Fact]
    public void Attack_ArcherUsesItsOwnIntervalAndRange()
    {
        // Arqueiro: intervalo de 1200 ms, alcance 6.
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("arqueiro"));
        var javali = AddMonster(zone, 11, 10, maxHp: 1000);

        zone.SetTarget(1, javali);
        zone.Step();
        Advance(zone, 1199);
        Assert.Single(DamageTo(1));
        Advance(zone, 1);

        Assert.Equal(2, DamageTo(1).Length);
        Assert.Equal(14 - 2, DamageTo(1)[0].Damage);
    }

    [Fact]
    public void Attack_MagicClassUsesMagicAttackAgainstMagicDefense()
    {
        // Mago nível 1: ataque mágico 16 contra defesa mágica 1.
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("mago"));
        var javali = AddMonster(zone, 9, 5);

        zone.SetTarget(1, javali);
        zone.Step();

        Assert.Equal(15, Assert.Single(DamageTo(1)).Damage);
    }

    [Fact]
    public void ReselectingTarget_DoesNotSpeedUpTheRhythm()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5);
        var outro = AddMonster(zone, 4, 5);

        zone.SetTarget(1, javali);
        zone.Step(); // t = 0: primeiro ataque
        Advance(zone, 500);
        zone.ClearTarget(1);
        zone.SetTarget(1, javali);
        Advance(zone); // t = 550
        zone.SetTarget(1, outro);
        Advance(zone); // t = 600
        Assert.Single(DamageTo(1));

        Advance(zone, 850); // t = 1450
        Assert.Single(DamageTo(1));
        Advance(zone); // t = 1500

        var second = DamageTo(1)[^1];
        Assert.Equal(2, DamageTo(1).Length);
        Assert.Equal(outro, second.TargetId);
    }

    [Fact]
    public void ClearTarget_StopsAttacking()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5);

        zone.SetTarget(1, javali);
        zone.Step();
        zone.ClearTarget(1);
        Advance(zone, 3000);

        Assert.Single(DamageTo(1));
        Assert.Null(BySession(zone, 1).TargetId);
    }

    // Alcance e linha de visão

    [Fact]
    public void OutOfRange_DoesNothingAndDoesNotMoveThenAttacksWhenClose()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 10, 5); // distância 5; o DK alcança 3
        zone.SetTarget(1, javali);
        _sessions.Sends.Clear();

        for (var i = 0; i < 40; i++)
        {
            Advance(zone);
        }

        Assert.Empty(DamageTo(1));
        Assert.Equal((5, 5), (BySession(zone, 1).X, BySession(zone, 1).Y));
        Assert.DoesNotContain(_sessions.Sends, s => s.Message is EntityMoved);

        zone.SetIntent(1, Direction.East);
        Advance(zone); // (5,5) -> (6,5): distância 4
        Assert.Empty(DamageTo(1));
        Advance(zone, 250); // (6,5) -> (7,5): distância 3, ataca andando
        zone.SetIntent(1, Direction.None);

        Assert.Equal((7, 5), (BySession(zone, 1).X, BySession(zone, 1).Y));
        Assert.Single(DamageTo(1));
    }

    [Fact]
    public void RangeIsChebyshev_DiagonalAtRangeAttacks()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 8, 8); // diagonal na borda do alcance 3 do DK

        zone.SetTarget(1, javali);
        zone.Step();

        Assert.Single(DamageTo(1));
    }

    /// <summary>
    /// Todas as classes atacam à distância (#229), com a mesma regra de
    /// alcance (Chebyshev) para todas: cada uma ataca exatamente no seu
    /// alcance e não ataca um tile além.
    /// </summary>
    [Theory]
    [InlineData("dk", 3)]
    [InlineData("arqueiro", 6)]
    [InlineData("mago", 5)]
    [InlineData("healer", 4)]
    public void EachClass_AttacksAtItsRangeAndNotOneTileBeyond(string classId, int range)
    {
        var atRange = CreateZone(id: "no-alcance");
        atRange.Join(1, "Ana", Combatant(classId));
        var near = AddMonster(atRange, 5 + range, 5);
        atRange.SetTarget(1, near);
        atRange.Step();

        var beyond = CreateZone(id: "alem-do-alcance");
        beyond.Join(2, "Brann", Combatant(classId));
        var far = AddMonster(beyond, 5 + range + 1, 5);
        beyond.SetTarget(2, far);
        for (var i = 0; i < 40; i++)
        {
            Advance(beyond);
        }

        Assert.Equal(near, Assert.Single(DamageTo(1)).TargetId);
        Assert.Empty(DamageTo(2));
        Assert.Equal(100, ById(beyond, far).CurrentHp);
    }

    [Fact]
    public void WithoutLineOfSight_DoesNothing()
    {
        var grid = ZoneGrid.FromRows(
        [
            "............",
            "............",
            "....#.......",
            "............",
        ]);
        var zone = CreateZone(grid, entryX: 2, entryY: 2);
        zone.Join(1, "Ana", Combatant("arqueiro"));
        var javali = AddMonster(zone, 7, 2);

        zone.SetTarget(1, javali);
        for (var i = 0; i < 40; i++)
        {
            Advance(zone);
        }

        Assert.Empty(DamageTo(1));
        Assert.Equal(100, ById(zone, javali).CurrentHp);
        Assert.Equal(javali, BySession(zone, 1).TargetId);
    }

    [Fact]
    public void CornerWithOneWall_StillAttacksButTwoWallsBlock()
    {
        var oneWall = ZoneGrid.FromRows(["...", ".#.", "..."]);
        var twoWalls = ZoneGrid.FromRows(["#..", ".#.", "..."]);

        foreach (var (grid, expected) in new[] { (oneWall, 1), (twoWalls, 0) })
        {
            var zone = CreateZone(grid, entryX: 0, entryY: 1, id: expected == 1 ? "um-muro" : "dois-muros");
            var session = expected == 1 ? 1L : 2L;
            zone.Join(session, "Ana", Combatant("dk"));
            var javali = AddMonster(zone, 1, 0);

            zone.SetTarget(session, javali);
            zone.Step();

            Assert.Equal(expected, DamageTo(session).Length);
        }
    }

    // Zona segura e alvos não atacáveis

    [Fact]
    public void SafeZone_AllowsTargetButNoAttack()
    {
        var zone = CreateZone(isSafe: true);
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5);

        zone.SetTarget(1, javali);
        for (var i = 0; i < 40; i++)
        {
            Advance(zone);
        }

        Assert.True(zone.IsSafe);
        Assert.Equal(javali, BySession(zone, 1).TargetId);
        Assert.Empty(DamageTo(1));
        Assert.False(BySession(zone, 1).InCombat);
    }

    [Fact]
    public void RealVila_IsSafeAndNoAttackHappens()
    {
        var zonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");
        Assert.True(WorldLoader.TryLoadDirectory(
            zonesDir, "vila-de-tharn", _clock, _sessions, TestGameData.Real, null, TextWriter.Null, out var world, out var error), error);
        var vila = world.Zones["vila-de-tharn"];
        Assert.True(vila.IsSafe);
        Assert.False(world.Zones["pastos-do-moinho"].IsSafe);
        Assert.True(vila.TryGetEntry(out var x, out var y));

        world.Join(1, "Ana", Combatant("dk"));
        var javali = vila.AddCreature(EntityKind.Monster, "Javali", 2, x + 1, y, MonsterStats);
        world.SetTarget(1, javali);
        for (var i = 0; i < 40; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(Tick));
            world.Step();
        }

        Assert.Empty(DamageTo(1));
        Assert.Equal(100, ById(vila, javali).CurrentHp);
    }

    [Fact]
    public void NpcAndPlayer_CanBeTargetedButAreNeverDamaged()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant("dk"));
        var npc = zone.AddCreature(EntityKind.Npc, "Ferreira", 10, 4, 5, MonsterStats);

        zone.SetTarget(1, npc);
        Advance(zone, 2000);
        Assert.Equal(npc, BySession(zone, 1).TargetId);

        zone.SetTarget(1, brann);
        Advance(zone, 2000);
        Assert.Equal(brann, BySession(zone, 1).TargetId);

        Assert.DoesNotContain(_sessions.Sends, s => s.Message is EntityDamaged);
        Assert.Equal(100, ById(zone, npc).CurrentHp);
        Assert.Equal(120, BySession(zone, 2).CurrentHp);
        Assert.False(BySession(zone, 1).InCombat);
    }

    // Escolha de alvo inválida

    [Fact]
    public void InvalidTargets_AreIgnoredAndKeepTheCurrentOne()
    {
        var zone = CreateZone();
        var other = CreateZone(id: "outra-zona");
        var ana = zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5);
        var longe = AddMonster(zone, 55, 5); // setor 3: fora da área de interesse
        var deOutraZona = AddMonster(other, 6, 5);

        zone.SetTarget(1, javali);
        zone.SetTarget(1, ana);
        zone.SetTarget(1, longe);
        zone.SetTarget(1, deOutraZona);
        zone.SetTarget(1, 9999);
        zone.SetTarget(1, -1);
        zone.SetTarget(99, javali);
        zone.ClearTarget(99);

        Assert.Equal(javali, BySession(zone, 1).TargetId);
    }

    [Fact]
    public void InvisibleTarget_IsNeverAttacked()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("arqueiro"));
        var longe = AddMonster(zone, 55, 5);

        zone.SetTarget(1, longe);
        Advance(zone, 2000);

        Assert.Null(BySession(zone, 1).TargetId);
        Assert.Empty(DamageTo(1));
    }

    [Fact]
    public void TargetLeavingZone_ClearsTheTarget()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant("dk"));
        zone.SetTarget(1, brann);
        zone.SetTarget(2, zone.TryGetEntity(1, out var ana) ? ana.EntityId : 0);

        zone.Leave(2);

        Assert.Null(BySession(zone, 1).TargetId);
        Assert.False(zone.TryGetEntityById(brann, out _));
    }

    // Estado em combate

    [Fact]
    public void InCombat_TurnsOnForAttackerAndTargetAndOffFiveSecondsAfterLastAttack()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5);
        Assert.False(BySession(zone, 1).InCombat);

        zone.SetTarget(1, javali);
        zone.Step();
        zone.ClearTarget(1);

        Assert.True(BySession(zone, 1).InCombat);
        Assert.True(ById(zone, javali).InCombat);

        Advance(zone, ZoneOptions.DefaultCombatTimeoutMs - 1);
        Assert.True(BySession(zone, 1).InCombat);
        Assert.True(ById(zone, javali).InCombat);

        Advance(zone, 1);
        Assert.False(BySession(zone, 1).InCombat);
        Assert.False(ById(zone, javali).InCombat);
    }

    [Fact]
    public void InCombat_LastsFromTheLastAttack()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5, maxHp: 1000);

        zone.SetTarget(1, javali);
        zone.Step();
        Advance(zone, 1500); // segundo ataque
        zone.ClearTarget(1);
        Advance(zone, 4999);
        Assert.True(BySession(zone, 1).InCombat);
        Advance(zone, 1);

        Assert.False(BySession(zone, 1).InCombat);
    }

    [Fact]
    public void CombatTimeout_ComesFromOptions()
    {
        var zone = new Zone(
            ZoneId, Open(20, 20), 5, 5, _clock, _sessions, new ZoneOptions { CombatTimeoutMs = 1000 }, random: new FixedCombatRandom(10));
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5);

        zone.SetTarget(1, javali);
        zone.Step();
        zone.ClearTarget(1);
        Advance(zone, 999);
        Assert.True(BySession(zone, 1).InCombat);
        Advance(zone, 1);

        Assert.False(BySession(zone, 1).InCombat);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CombatTimeout_MustBePositive(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(new ZoneOptions { CombatTimeoutMs = value }.Validate);
    }

    [Fact]
    public void CombatTimeout_DefaultIsFiveSeconds()
    {
        Assert.Equal(5000, new ZoneOptions().CombatTimeoutMs);
    }

    [Fact]
    public void InCombat_FinishingStepInsideExitDoesNotRequestChange()
    {
        var exit = new ZoneExit(9, 0, 1, 5, "b", 1, 2);
        var zone = CreateZone(Open(10, 5), entryX: 7, entryY: 2, exits: [exit]);
        zone.ActivateExit(0);
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 8, 1, maxHp: 1000);

        zone.SetTarget(1, javali);
        zone.SetIntent(1, Direction.East);
        zone.Step(); // (7,2) -> (8,2) e ataca
        Advance(zone, 250); // (8,2) -> (9,2), dentro da saída
        zone.SetIntent(1, Direction.None);
        Advance(zone, 250); // fim do passo dentro da saída, em combate

        Assert.Empty(zone.ExitRequests);
        Assert.Equal((9, 2), (BySession(zone, 1).X, BySession(zone, 1).Y));
        Assert.True(BySession(zone, 1).InCombat);
    }

    // Morte do alvo

    [Fact]
    public void DeadTarget_IsNoLongerAttacked()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5, maxHp: 15);

        zone.SetTarget(1, javali);
        zone.Step();
        Advance(zone, 1500);
        Advance(zone, 1500);
        Advance(zone, 1500);

        Assert.Equal(
            new[] { (10, 334), (10, 0) },
            DamageTo(1).Select(d => (d.Damage, d.TargetHpPermille)).ToArray());
        Assert.Equal(0, ById(zone, javali).CurrentHp);
        Assert.Equal(javali, BySession(zone, 1).TargetId);
    }

    [Fact]
    public void DeadAttacker_DoesNotAttack()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk", hp: 0));
        var javali = AddMonster(zone, 6, 5);

        zone.SetTarget(1, javali);
        Advance(zone, 2000);

        Assert.Empty(DamageTo(1));
    }

    [Fact]
    public void PlayerWithoutCombatProfile_DoesNotAttack()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana");
        var javali = AddMonster(zone, 6, 5);

        zone.SetTarget(1, javali);
        Advance(zone, 2000);

        Assert.Equal(javali, BySession(zone, 1).TargetId);
        Assert.Empty(DamageTo(1));
    }

    [Theory]
    [InlineData(1000, 1000, 1000)]
    [InlineData(999, 1000, 999)]
    [InlineData(1, 1000, 1)]
    [InlineData(1, 3000, 1)]
    [InlineData(2999, 3000, 1000)]
    [InlineData(5, 15, 334)]
    [InlineData(0, 15, 0)]
    public void HpPermille_RoundsUpWhileAlive(int hp, int maxHp, int expected)
    {
        Assert.Equal(expected, Zone.HpPermille(new Vitals(maxHp, 1, hp)));
    }

    // Mensagens

    [Fact]
    public void EntityDamaged_ReachesWhoSeesTheTargetIncludingAttackerButNotFarSessions()
    {
        var zone = CreateZone();
        var ana = zone.Join(1, "Ana", Combatant("dk"));
        zone.JoinAt(2, "Brann", 10, 10, Combatant("dk"));
        zone.JoinAt(3, "Cael", 55, 10, Combatant("dk"));
        var javali = AddMonster(zone, 6, 5);

        zone.SetTarget(1, javali);
        zone.Step();

        var expected = new EntityDamaged(ana, javali, 10, 900);
        Assert.Equal([expected], DamageTo(1));
        Assert.Equal([expected], DamageTo(2));
        Assert.Empty(DamageTo(3));
    }

    [Fact]
    public void Creatures_NeverReceiveMessages()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk"));
        var javali = AddMonster(zone, 6, 5);
        zone.AddCreature(EntityKind.Npc, "Ferreira", 10, 7, 7, MonsterStats);

        zone.SetTarget(1, javali);
        zone.SetIntent(1, Direction.South);
        for (var i = 0; i < 20; i++)
        {
            Advance(zone);
        }

        zone.Leave(1);

        Assert.All(_sessions.Sends, s => Assert.Equal(1L, s.SessionId));
    }

    // Criaturas na zona

    [Fact]
    public void AddCreature_SpawnsWithKindAndLevelToWhoSeesTheTile()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant("dk", level: 4));
        zone.JoinAt(2, "Brann", 55, 5);
        _sessions.Sends.Clear();

        var javali = AddMonster(zone, 6, 5, level: 3);
        var npc = zone.AddCreature(EntityKind.Npc, "Ferreira", 10, 8, 5, MonsterStats);

        Assert.Equal(
            new IServerMessage[]
            {
                new EntitySpawned(javali, "Javali", 6, 5, EntityKind.Monster, 3),
                new EntitySpawned(npc, "Ferreira", 8, 5, EntityKind.Npc, 10),
            },
            _sessions.SentTo(1));
        Assert.Empty(_sessions.SentTo(2));
        Assert.Equal(4, zone.Count);
        Assert.False(zone.HasSession(0));

        var info = ById(zone, javali);
        Assert.Equal((EntityKind.Monster, 3, 100, 100), (info.Kind, info.Level, info.CurrentHp, info.MaxHp));
    }

    [Fact]
    public void JoiningPlayer_SeesCreaturesAndOthersSeeItsLevel()
    {
        var zone = CreateZone();
        var javali = AddMonster(zone, 6, 5, level: 3);
        zone.Join(1, "Ana", Combatant("dk"));
        _sessions.Sends.Clear();

        var brann = zone.JoinAt(2, "Brann", 7, 5, Combatant("mago", level: 9));

        Assert.Contains(new EntitySpawned(javali, "Javali", 6, 5, EntityKind.Monster, 3), _sessions.SentTo(2));
        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(brann, "Brann", 7, 5, EntityKind.Player, 9), TestAppearance.Empty(brann) },
            _sessions.SentTo(1));

        // Criatura não tem aparência.
        Assert.DoesNotContain(_sessions.SentTo(2), m => m is EntityAppearance a && a.EntityId == javali);
    }

    [Fact]
    public void WalkingIntoRange_ReceivesCreatureSpawnWithKind()
    {
        var zone = CreateZone();
        var longe = AddMonster(zone, 50, 5, level: 5);
        zone.JoinAt(1, "Ana", 31, 5);
        Assert.DoesNotContain(_sessions.SentTo(1), m => m is EntitySpawned s && s.EntityId == longe);

        zone.SetIntent(1, Direction.East);
        Advance(zone); // (31,5) -> (32,5): setor 2, vizinho do setor 3 do javali

        Assert.Contains(new EntitySpawned(longe, "Javali", 50, 5, EntityKind.Monster, 5), _sessions.SentTo(1));
    }

    [Fact]
    public void AddCreature_InvalidKindOrTile_Throws()
    {
        var zone = CreateZone(ZoneGrid.FromRows(["..#"]), entryX: 0, entryY: 0);

        Assert.Throws<ArgumentException>(() => zone.AddCreature(EntityKind.Player, "X", 1, 0, 0, MonsterStats));
        Assert.Throws<ArgumentException>(() => zone.AddCreature((EntityKind)9, "X", 1, 0, 0, MonsterStats));
        Assert.Throws<ArgumentException>(() => zone.AddCreature(EntityKind.Monster, "X", 1, 2, 0, MonsterStats));
        Assert.Throws<ArgumentException>(() => zone.AddCreature(EntityKind.Monster, "X", 1, 5, 0, MonsterStats));
        Assert.Equal(0, zone.Count);
    }

    [Fact]
    public void Creatures_DoNotMove()
    {
        var zone = CreateZone();
        var javali = AddMonster(zone, 6, 5);

        for (var i = 0; i < 20; i++)
        {
            Advance(zone);
        }

        Assert.Equal((6, 5, false), (ById(zone, javali).X, ById(zone, javali).Y, ById(zone, javali).IsMoving));
    }

    // Troca de zona

    [Fact]
    public void Transfer_KeepsCombatProfileAndLastCombatInstant()
    {
        var a = new Zone("a", Open(10, 5), 7, 2, _clock, _sessions, ids: _ids, exits: [new ZoneExit(9, 0, 1, 5, "b", 1, 2)], random: new FixedCombatRandom(10));
        var b = new Zone("b", Open(10, 5), 5, 2, _clock, _sessions, ids: _ids, random: new FixedCombatRandom(10));
        var world = new GameWorld([a, b], "a", TextWriter.Null);
        var combat = Combatant("dk", level: 6);
        world.Join(1, "Ana", combat);

        a.SetInCombat(1, false);
        world.SetIntent(1, Direction.East);
        for (var i = 0; i < 3; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(250));
            world.Step();
        }

        Assert.True(b.TryGetEntity(1, out var arrived));
        Assert.Equal(6, arrived.Level);
        Assert.False(arrived.InCombat);
        Assert.True(b.TryGetTransferState(1, out var kept, out var last));
        Assert.Same(combat.Vitals, kept!.Vitals);
        Assert.Equal(combat, kept);
        Assert.Null(last);

        var javali = AddMonster(b, 2, 2);
        world.SetTarget(1, javali);
        world.Step();
        Assert.Single(DamageTo(1));
        world.ClearTarget(1);
        Assert.Null(BySession(b, 1).TargetId);
    }

    [Fact]
    public void Arrive_WithLastCombatInstant_KeepsInCombatUntilItExpires()
    {
        var zone = CreateZone();
        _clock.Advance(TimeSpan.FromSeconds(10));

        zone.Arrive(1, 50, "Ana", 5, 5, inCombat: false, Combatant("dk"), lastCombatAt: TimeSpan.FromSeconds(7));
        Assert.True(BySession(zone, 1).InCombat);
        Advance(zone, 1999);
        Assert.True(BySession(zone, 1).InCombat);
        Advance(zone, 1);

        Assert.False(BySession(zone, 1).InCombat);
    }
}
