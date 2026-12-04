using Valdren.Server.World;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>Mapas e dados de monstro montados no código, para os testes de monstro.</summary>
public static class MonsterTestWorld
{
    /// <summary>Grade toda livre.</summary>
    public static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    /// <summary>Mapa com a grade, os pontos e as saídas dados, sem nada desenhado.</summary>
    public static ZoneMap Map(ZoneGrid grid, IReadOnlyList<ZonePoint> points, IReadOnlyList<ZoneExit>? exits = null, bool isSafe = false)
    {
        var empty = ZoneTileLayer.FromGids(grid.Width, grid.Height, new uint[grid.Width * grid.Height]);
        return new ZoneMap(grid, exits ?? [], points, empty, empty, [], isSafe);
    }

    /// <summary>
    /// Monstro de teste com defesa física 2 e mágica 1 (o DK nível 1 tira 10),
    /// ataque físico <paramref name="attack"/> (com 20, tira 10 do DK nível 1),
    /// sem ganho por nível.
    /// </summary>
    public static MonsterData Monster(
        string id,
        MonsterBehavior behavior,
        int perception = 0,
        int chase = 10,
        int hp = 100,
        int attack = 20,
        int interval = 1000,
        int range = 1,
        int step = 300,
        int respawn = 10000,
        int minLevel = 1,
        int maxLevel = 5) =>
        new(
            id,
            "Monstro " + id,
            minLevel,
            maxLevel,
            behavior,
            new CharacterStats(hp, 1, attack, 0, 2, 1, interval, range, 0, 0),
            CharacterStats.Zero,
            AttackType.Physical,
            step,
            perception,
            chase,
            respawn,
            10,
            2);

    /// <summary>Dados do jogo com as classes reais e os monstros dados.</summary>
    public static GameData Data(params MonsterData[] monsters) => new(TestGameData.Real.Classes, monsters);

    /// <summary>Ponto <c>monstro</c>.</summary>
    public static ZonePoint Point(int x, int y, string id, int quantity = 1, int radius = 0, int? level = null) =>
        new(x, y, ZonePointType.Monster, id, quantity, radius, level);

    /// <summary>Perfil de combate de uma classe real.</summary>
    public static PlayerCombatant Combatant(string classId, int level = 1, int? hp = null)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, level);
        return new PlayerCombatant(level, stats, Vitals.FromStats(stats, hp), cls.BasicAttack);
    }
}

/// <summary>
/// Surgimento dos monstros a partir dos pontos <c>monstro</c> do mapa e
/// validação dos pontos contra os dados do jogo (<see cref="Zone.FromMap"/>).
/// </summary>
public class MonsterSpawnTests
{
    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private Zone Create(ZoneMap map, GameData? data, ICombatRandom? behavior = null, string id = "zona-de-monstros") =>
        Zone.FromMap(id, map, _clock, _sessions, gameData: data, behaviorRandom: behavior ?? new FixedCombatRandom(0));

    private static MonsterInfo Info(Zone zone, int entityId)
    {
        Assert.True(zone.TryGetMonster(entityId, out var info));
        return info;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(2026)]
    public void QuantityAndRadius_AllInFreeTilesWithinRadiusOutsideExits(int seed)
    {
        var grid = ZoneGrid.FromRows(
        [
            "..........",
            "..........",
            "...#......",
            "....#.....",
            "..........",
            "..........",
            "..........",
        ]);
        var exit = new ZoneExit(6, 0, 1, 7, "outra", 0, 0);
        var data = MonsterTestWorld.Data(MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive));
        var map = MonsterTestWorld.Map(grid, [MonsterTestWorld.Point(4, 4, "lobo", quantity: 6, radius: 2)], [exit]);

        var zone = Create(map, data, new SystemCombatRandom(new Random(seed)));

        Assert.Equal(6, zone.MonsterIds.Count);
        foreach (var id in zone.MonsterIds)
        {
            var info = Info(zone, id);
            Assert.InRange(TileDistance.Chebyshev(info.X, info.Y, 4, 4), 0, 2);
            Assert.False(grid.IsBlocked(info.X, info.Y));
            Assert.NotEqual(6, info.X);
            Assert.Equal((4, 4), (info.SpawnX, info.SpawnY));
            Assert.Equal(MonsterState.Wander, info.State);
        }

        var point = Assert.Single(zone.SpawnPoints);
        Assert.Equal(zone.MonsterIds, point.Members);
    }

    [Fact]
    public void CandidateTiles_IncludeThePointAndSkipBlockedAndExits()
    {
        var grid = ZoneGrid.FromRows(["...", ".#.", "..."]);
        var point = new MonsterSpawnPoint(0, 0, MonsterTestWorld.Monster("lobo", MonsterBehavior.Passive), 1, 1, 1);

        var tiles = point.CandidateTiles((x, y) => !grid.IsBlocked(x, y) && x != 1);

        Assert.Equal([(0, 0), (0, 1)], tiles);
    }

    [Fact]
    public void Defaults_OneMonsterOnThePointAtTheLowestLevel()
    {
        var data = MonsterTestWorld.Data(MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive, hp: 40, minLevel: 3, maxLevel: 5));
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [new ZonePoint(5, 6, ZonePointType.Monster, "lobo")]);

        var zone = Create(map, data);

        var info = Info(zone, Assert.Single(zone.MonsterIds));
        Assert.Equal((5, 6, 3, "lobo"), (info.X, info.Y, info.Level, info.MonsterId));
        Assert.Equal((40, 40), (info.CurrentHp, info.MaxHp));
        Assert.True(zone.TryGetEntityById(info.EntityId, out var entity));
        Assert.Equal((EntityKind.Monster, "Monstro lobo", 3), (entity.Kind, entity.Name, entity.Level));
    }

    [Fact]
    public void PointLevel_SetsLevelAndStats()
    {
        var monster = MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive, hp: 40) with
        {
            PerLevel = new CharacterStats(10, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        };
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo", level: 4)]);

        var zone = Create(map, MonsterTestWorld.Data(monster));

        var info = Info(zone, Assert.Single(zone.MonsterIds));
        Assert.Equal((4, 70), (info.Level, info.MaxHp));
    }

    [Fact]
    public void PlayerJoining_SeesMonsterSpawnWithKindNameAndLevel()
    {
        var data = MonsterTestWorld.Data(MonsterTestWorld.Monster("lobo", MonsterBehavior.Aggressive, perception: 3));
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(8, 8, "lobo", level: 2)]);
        var zone = Create(map, data);
        var monster = Assert.Single(zone.MonsterIds);

        zone.JoinAt(1, "Ana", 2, 2, MonsterTestWorld.Combatant("dk"));

        Assert.Contains(new EntitySpawned(monster, "Monstro lobo", 8, 8, EntityKind.Monster, 2), _sessions.SentTo(1));
    }

    [Fact]
    public void UnknownMonsterId_Fails()
    {
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "dragao")]);

        var ex = Assert.Throws<ArgumentException>(() => Create(map, MonsterTestWorld.Data()));

        Assert.Contains("'dragao'", ex.Message);
        Assert.Contains("(5, 5)", ex.Message);
        Assert.Contains("'zona-de-monstros'", ex.Message);
        Assert.Contains("não existe em data/monsters.json", ex.Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void LevelOutsideRange_Fails(int level)
    {
        var data = MonsterTestWorld.Data(MonsterTestWorld.Monster("lobo", MonsterBehavior.Passive, minLevel: 2, maxLevel: 5));
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo", level: level)]);

        var ex = Assert.Throws<ArgumentException>(() => Create(map, data));

        Assert.Contains($"nível {level}", ex.Message);
        Assert.Contains("2 a 5", ex.Message);
    }

    [Fact]
    public void MonsterPointInSafeZone_Fails()
    {
        var data = MonsterTestWorld.Data(MonsterTestWorld.Monster("lobo", MonsterBehavior.Passive));
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo")], isSafe: true);

        var ex = Assert.Throws<ArgumentException>(() => Create(map, data));

        Assert.Contains("zona segura", ex.Message);
    }

    [Fact]
    public void MonsterPointOnBlockedTile_Fails()
    {
        var data = MonsterTestWorld.Data(MonsterTestWorld.Monster("lobo", MonsterBehavior.Passive));
        var map = MonsterTestWorld.Map(ZoneGrid.FromRows(["...", ".#.", "..."]), [MonsterTestWorld.Point(1, 1, "lobo")]);

        var ex = Assert.Throws<ArgumentException>(() => Create(map, data));

        Assert.Contains("bloqueado", ex.Message);
    }

    [Fact]
    public void MonsterPointInsideExit_Fails()
    {
        var data = MonsterTestWorld.Data(MonsterTestWorld.Monster("lobo", MonsterBehavior.Passive));
        var map = MonsterTestWorld.Map(
            MonsterTestWorld.Open(5, 5), [MonsterTestWorld.Point(4, 2, "lobo")], [new ZoneExit(4, 0, 1, 5, "outra", 0, 0)]);

        var ex = Assert.Throws<ArgumentException>(() => Create(map, data));

        Assert.Contains("saída", ex.Message);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void QuantityOutsideGroupSize_Fails(int quantity)
    {
        var monster = MonsterTestWorld.Monster("lobo", MonsterBehavior.Aggressive) with { MinGroupSize = 3, MaxGroupSize = 4 };
        var map = MonsterTestWorld.Map(
            MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo", quantity: quantity, radius: 2)]);

        var ex = Assert.Throws<ArgumentException>(() => Create(map, MonsterTestWorld.Data(monster)));

        Assert.Contains("'lobo'", ex.Message);
        Assert.Contains("(5, 5)", ex.Message);
        Assert.Contains("'zona-de-monstros'", ex.Message);
        Assert.Contains($"quantidade {quantity}", ex.Message);
        Assert.Contains("tamanho de grupo do monstro (3 a 4)", ex.Message);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void QuantityInsideGroupSize_IsAccepted(int quantity)
    {
        var monster = MonsterTestWorld.Monster("lobo", MonsterBehavior.Aggressive) with { MinGroupSize = 3, MaxGroupSize = 4 };
        var map = MonsterTestWorld.Map(
            MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo", quantity: quantity, radius: 2)]);

        var zone = Create(map, MonsterTestWorld.Data(monster));

        Assert.Equal(quantity, zone.MonsterIds.Count);
    }

    [Fact]
    public void MonsterWithoutGroupSize_AcceptsAnyQuantity()
    {
        var map = MonsterTestWorld.Map(
            MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo", quantity: 1), MonsterTestWorld.Point(10, 10, "lobo", quantity: 6, radius: 2)]);

        var zone = Create(map, MonsterTestWorld.Data(MonsterTestWorld.Monster("lobo", MonsterBehavior.Aggressive)));

        Assert.Equal(7, zone.MonsterIds.Count);
    }

    [Fact]
    public void MonsterSkills_AreResolvedOnThePointInListOrder()
    {
        var data = new GameData(
            TestGameData.Real.Classes,
            [MonsterTestWorld.Monster("lobo", MonsterBehavior.Aggressive) with { Skills = ["lanca-de-cinza", "marca-da-fraqueza"] }],
            skills: TestGameData.Real.Skills);
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo")]);

        var zone = Create(map, data);

        Assert.Equal(["lanca-de-cinza", "marca-da-fraqueza"], Assert.Single(zone.SpawnPoints).Skills.Select(s => s.Id));
    }

    [Fact]
    public void MonsterSkillOfAClass_FailsWhenBuildingTheZone()
    {
        var data = new GameData(
            TestGameData.Real.Classes,
            [MonsterTestWorld.Monster("lobo", MonsterBehavior.Aggressive) with { Skills = ["talho-firme"] }],
            skills: TestGameData.Real.Skills);
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo")]);

        var ex = Assert.Throws<ArgumentException>(() => Create(map, data));

        Assert.Contains("'talho-firme'", ex.Message);
    }

    [Fact]
    public void MapWithMonsterPointWithoutGameData_Fails()
    {
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(5, 5, "lobo")]);

        var ex = Assert.Throws<ArgumentException>(() => Create(map, data: null));

        Assert.Contains("dados do jogo", ex.Message);
    }

    [Fact]
    public void MapWithoutMonsterPoints_NeedsNoGameData()
    {
        var map = MonsterTestWorld.Map(MonsterTestWorld.Open(5, 5), [new ZonePoint(1, 1, ZonePointType.Entry, null)]);

        var zone = Create(map, data: null);

        Assert.Empty(zone.MonsterIds);
        Assert.Empty(zone.SpawnPoints);
    }

    [Fact]
    public void RealPastos_SpawnEveryMonsterOfEveryPoint()
    {
        var map = TmjZoneReader.ReadFile(Path.Combine(AppContext.BaseDirectory, "data", "zones", "pastos-do-moinho.tmj"));

        var zone = Create(map, TestGameData.Real, new SystemCombatRandom(), "pastos-do-moinho");

        Assert.Equal(29, zone.MonsterIds.Count);
        foreach (var id in zone.MonsterIds)
        {
            var info = Info(zone, id);
            var point = zone.SpawnPoints.Single(p => p.X == info.SpawnX && p.Y == info.SpawnY);
            Assert.InRange(TileDistance.Chebyshev(info.X, info.Y, point.X, point.Y), 0, point.Radius);
            Assert.False(zone.Grid.IsBlocked(info.X, info.Y));
            Assert.Equal(point.Level, info.Level);
        }
    }
}
