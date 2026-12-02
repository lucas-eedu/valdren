using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// IA dos monstros de ponto, sem rede: o tempo vem do <see cref="FakeClock"/>,
/// a rede é um <see cref="RecordingSessionControl"/>, o dano é fixo no meio da
/// variação (dano = base) e o sorteio do comportamento devolve sempre o menor
/// valor (pausa de vagar de 2000 ms, primeiro passo válido na ordem N, NE, L,
/// SE, S, SO, O, NO, primeiro tile do raio).
/// </summary>
public class MonsterAiTests
{
    private const string ZoneId = "zona-de-monstros";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private Zone Create(ZoneGrid grid, IReadOnlyList<ZonePoint> points, params MonsterData[] monsters) =>
        CreateWithExits(grid, points, [], monsters);

    private Zone CreateWithExits(ZoneGrid grid, IReadOnlyList<ZonePoint> points, IReadOnlyList<ZoneExit> exits, params MonsterData[] monsters) =>
        Zone.FromMap(
            ZoneId,
            MonsterTestWorld.Map(grid, points, exits),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: MonsterTestWorld.Data(monsters),
            behaviorRandom: new FixedCombatRandom(0));

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    /// <summary>Avança de <see cref="Tick"/> em <see cref="Tick"/> até a condição valer.</summary>
    private void AdvanceUntil(Zone zone, Func<bool> condition, int maxMilliseconds = 20000)
    {
        for (var t = 0; t < maxMilliseconds && !condition(); t += Tick)
        {
            Advance(zone);
        }

        Assert.True(condition(), "A condição não aconteceu no tempo esperado.");
    }

    private void AdvanceFor(Zone zone, int milliseconds)
    {
        for (var t = 0; t < milliseconds; t += Tick)
        {
            Advance(zone);
        }
    }

    private static MonsterInfo Monster(Zone zone, int entityId)
    {
        Assert.True(zone.TryGetMonster(entityId, out var info));
        return info;
    }

    private static ZoneEntityInfo Player(Zone zone, long sessionId)
    {
        Assert.True(zone.TryGetEntity(sessionId, out var info));
        return info;
    }

    /// <summary>Golpes dados pela entidade, como a sessão os recebeu.</summary>
    private EntityDamaged[] DamageFrom(int attackerId, long sessionId = 1) =>
        _sessions.SentTo(sessionId).OfType<EntityDamaged>().Where(d => d.AttackerId == attackerId).ToArray();

    /// <summary>Golpes recebidos pela entidade, como a sessão os recebeu.</summary>
    private EntityDamaged[] DamageTo(int targetId, long sessionId = 1) =>
        _sessions.SentTo(sessionId).OfType<EntityDamaged>().Where(d => d.TargetId == targetId).ToArray();

    // Agressivo

    [Fact]
    public void Aggressive_PerceivesChasesAndAttacksPlayer()
    {
        var saqueador = MonsterTestWorld.Monster("saqueador", MonsterBehavior.Aggressive, perception: 5, interval: 1000);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "saqueador")], saqueador);
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        Advance(zone);
        Assert.Equal((MonsterState.Chase, (int?)ana), (Monster(zone, monster).State, Monster(zone, monster).TargetId));

        AdvanceUntil(zone, () => DamageFrom(monster).Length > 0);

        // Ataque 20 contra defesa física 10 do DK nível 1: dano 10.
        var hit = DamageFrom(monster)[0];
        Assert.Equal((monster, ana, 10), (hit.AttackerId, hit.TargetId, hit.Damage));
        Assert.Equal(110, Player(zone, 1).CurrentHp);
        Assert.True(Player(zone, 1).InCombat);
        Assert.Contains(1L, zone.DamagedSessions);
        Assert.True(TileDistance.Chebyshev(Monster(zone, monster).X, Monster(zone, monster).Y, 24, 10) <= 1);
        Assert.Contains(_sessions.SentTo(1), m => m is EntityMoved moved && moved.EntityId == monster);

        // O próximo golpe respeita o intervalo do monstro.
        AdvanceFor(zone, 950);
        Assert.Single(DamageFrom(monster));
        Advance(zone);
        Assert.Equal(2, DamageFrom(monster).Length);
        Assert.Equal([1L], zone.DamagedSessions);
    }

    [Fact]
    public void Aggressive_DoesNotPerceiveOutsideRadius()
    {
        var saqueador = MonsterTestWorld.Monster("saqueador", MonsterBehavior.Aggressive, perception: 5);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "saqueador")], saqueador);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 26, 10, MonsterTestWorld.Combatant("dk"));

        AdvanceFor(zone, 1500);

        Assert.Equal(MonsterState.Wander, Monster(zone, monster).State);
        Assert.Null(Monster(zone, monster).TargetId);
        Assert.Empty(DamageFrom(monster));
    }

    [Fact]
    public void Aggressive_DoesNotPerceiveWithoutLineOfSight()
    {
        var rows = Enumerable.Repeat("......................#.................", 20).ToArray();
        var saqueador = MonsterTestWorld.Monster("saqueador", MonsterBehavior.Aggressive, perception: 5);
        var zone = Create(ZoneGrid.FromRows(rows), [MonsterTestWorld.Point(20, 10, "saqueador")], saqueador);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));

        AdvanceFor(zone, 1500);

        Assert.Equal(MonsterState.Wander, Monster(zone, monster).State);
        Assert.Empty(DamageFrom(monster));
    }

    [Fact]
    public void Aggressive_DoesNotPerceiveDeadPlayer()
    {
        var saqueador = MonsterTestWorld.Monster("saqueador", MonsterBehavior.Aggressive, perception: 5);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "saqueador")], saqueador);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 22, 10, MonsterTestWorld.Combatant("dk", hp: 0));

        AdvanceFor(zone, 1500);

        Assert.Equal(MonsterState.Wander, Monster(zone, monster).State);
    }

    [Fact]
    public void Aggressive_PerceivesTheNearestPlayer()
    {
        var saqueador = MonsterTestWorld.Monster("saqueador", MonsterBehavior.Aggressive, perception: 5);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "saqueador")], saqueador);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 24, 10, MonsterTestWorld.Combatant("dk"));
        var brann = zone.JoinAt(2, "Brann", 18, 12, MonsterTestWorld.Combatant("dk"));

        Advance(zone);

        Assert.Equal(brann, Monster(zone, monster).TargetId);
    }

    // Defensivo

    [Fact]
    public void Defensive_OnlyAttacksAfterBeingAttackedAndAttacksTheAttacker()
    {
        var javali = MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, interval: 1000);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "javali")], javali);
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(2, "Brann", 19, 10, MonsterTestWorld.Combatant("dk"));

        AdvanceFor(zone, 1500);
        Assert.Equal(MonsterState.Wander, Monster(zone, monster).State);
        Assert.Empty(DamageFrom(monster));

        zone.SetTarget(1, monster);
        Advance(zone);

        Assert.Equal((MonsterState.Chase, (int?)ana), (Monster(zone, monster).State, Monster(zone, monster).TargetId));
        AdvanceUntil(zone, () => DamageFrom(monster).Length > 0);
        Assert.All(DamageFrom(monster), d => Assert.Equal(ana, d.TargetId));
        Assert.Equal(120, Player(zone, 2).CurrentHp);
    }

    [Fact]
    public void Defensive_InChase_KeepsItsTargetWhenAnotherPlayerHits()
    {
        var javali = MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, hp: 1000);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "javali")], javali);
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(2, "Brann", 19, 10, MonsterTestWorld.Combatant("dk"));

        zone.SetTarget(1, monster);
        Advance(zone);
        zone.SetTarget(2, monster);
        AdvanceFor(zone, 2000);

        Assert.Equal(ana, Monster(zone, monster).TargetId);
        Assert.Contains(DamageTo(monster), d => d.AttackerId != ana);
    }

    // Passivo

    [Fact]
    public void Passive_FleesFromAttackerAndNeverAttacks()
    {
        var coelho = MonsterTestWorld.Monster("coelho", MonsterBehavior.Passive, hp: 1000, chase: 10);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "coelho")], coelho);
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 17, 10, MonsterTestWorld.Combatant("arqueiro"));

        zone.SetTarget(1, monster);
        Advance(zone);
        Assert.Equal((MonsterState.Flee, (int?)ana), (Monster(zone, monster).State, Monster(zone, monster).TargetId));

        AdvanceFor(zone, 2000);

        var info = Monster(zone, monster);
        Assert.Equal(MonsterState.Flee, info.State);
        Assert.True(TileDistance.Chebyshev(info.X, info.Y, 17, 10) > 3, "O coelho não se afastou do atacante.");
        Assert.True(TileDistance.Chebyshev(info.X, info.Y, 20, 10) <= coelho.ChaseRadiusTiles);
        Assert.Empty(DamageFrom(monster));
        Assert.Equal(90, Player(zone, 1).CurrentHp);
    }

    [Fact]
    public void Passive_StopsFleeingWhenOutOfCombatAndReturnsWithFullHp()
    {
        var coelho = MonsterTestWorld.Monster("coelho", MonsterBehavior.Passive, hp: 100);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "coelho")], coelho);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 17, 10, MonsterTestWorld.Combatant("arqueiro"));

        zone.SetTarget(1, monster);
        Advance(zone);
        zone.ClearTarget(1);
        Assert.True(Monster(zone, monster).CurrentHp < 100);

        AdvanceFor(zone, ZoneOptions.DefaultCombatTimeoutMs - 100);
        Assert.Equal(MonsterState.Flee, Monster(zone, monster).State);

        AdvanceUntil(zone, () => Monster(zone, monster).State == MonsterState.Wander);

        var info = Monster(zone, monster);
        Assert.Equal((20, 10, 100), (info.X, info.Y, info.CurrentHp));
        Assert.Empty(DamageFrom(monster));
    }

    [Fact]
    public void Passive_StopsFleeingWhenAttackerLeaves()
    {
        var coelho = MonsterTestWorld.Monster("coelho", MonsterBehavior.Passive, hp: 1000);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "coelho")], coelho);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 17, 10, MonsterTestWorld.Combatant("arqueiro"));
        zone.JoinAt(2, "Brann", 25, 15, MonsterTestWorld.Combatant("dk"));

        zone.SetTarget(1, monster);
        Advance(zone);
        zone.Leave(1);
        AdvanceFor(zone, 500);

        Assert.NotEqual(MonsterState.Flee, Monster(zone, monster).State);
        Assert.Null(Monster(zone, monster).TargetId);
    }

    // Voltar

    [Fact]
    public void Return_PastChaseRadius_IgnoresAttacksAndRecoversHpAtThePoint()
    {
        var javali = MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, hp: 100, chase: 4, attack: 12);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(10, 10, "javali")], javali);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 11, 10, MonsterTestWorld.Combatant("dk"));

        zone.SetTarget(1, monster);
        Advance(zone);
        zone.ClearTarget(1);
        zone.SetIntent(1, Direction.East);
        Assert.Equal(90, Monster(zone, monster).CurrentHp);

        AdvanceUntil(zone, () => Monster(zone, monster).State == MonsterState.Return);
        zone.SetIntent(1, Direction.None);
        var returning = Monster(zone, monster);
        Assert.True(returning.X > 11, "O javali não chegou a perseguir.");
        Assert.Null(returning.TargetId);
        Assert.Equal(90, returning.CurrentHp);

        // Um arqueiro mira o javali na volta, com alcance e visão: nenhum golpe
        // sai. A mira sai a um tile do ponto, para o golpe não cair no passo da chegada.
        zone.JoinAt(2, "Cael", 10, 13, MonsterTestWorld.Combatant("arqueiro"));
        zone.SetTarget(2, monster);
        var aimedTicks = 0;
        while (Monster(zone, monster).State == MonsterState.Return)
        {
            var info = Monster(zone, monster);
            if (TileDistance.Chebyshev(info.X, info.Y, 10, 10) <= 1)
            {
                zone.ClearTarget(2);
            }
            else
            {
                aimedTicks++;
            }

            Assert.True(aimedTicks < 1000, "O javali não voltou.");
            Advance(zone);
        }

        var home = Monster(zone, monster);
        Assert.True(aimedTicks > 0);
        Assert.Empty(DamageTo(monster, sessionId: 2));
        Assert.Equal((MonsterState.Wander, 10, 10, 100), (home.State, home.X, home.Y, home.CurrentHp));
        Assert.Null(home.TargetId);
        Assert.False(zone.TryGetEntityById(monster, out var entity) && entity.InCombat);
    }

    [Fact]
    public void Return_WhenTargetLeavesOrDies()
    {
        var javali = MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, hp: 1000);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(10, 10, "javali")], javali);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 11, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(2, "Brann", 11, 11, MonsterTestWorld.Combatant("dk", hp: 5));

        zone.SetTarget(1, monster);
        Advance(zone);
        Assert.Equal(MonsterState.Chase, Monster(zone, monster).State);
        zone.Leave(1);
        Advance(zone);
        Assert.NotEqual(MonsterState.Chase, Monster(zone, monster).State);

        // Brann provoca com 5 de vida e morre no primeiro golpe: o javali desiste.
        AdvanceUntil(zone, () => Monster(zone, monster).State == MonsterState.Wander);
        zone.SetTarget(2, monster);
        AdvanceUntil(zone, () => Player(zone, 2).CurrentHp == 0);
        Advance(zone);

        Assert.NotEqual(MonsterState.Chase, Monster(zone, monster).State);
        Assert.Null(Monster(zone, monster).TargetId);
    }

    // Grupo

    [Fact]
    public void Group_SamePointEntersCombatTogetherAgainstTheSamePlayer()
    {
        var javali = MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, hp: 1000);
        var outro = MonsterTestWorld.Monster("outro", MonsterBehavior.Defensive, hp: 1000);
        var zone = Create(
            MonsterTestWorld.Open(40, 20),
            [MonsterTestWorld.Point(10, 10, "javali", quantity: 3, radius: 1), MonsterTestWorld.Point(14, 10, "outro")],
            javali,
            outro);
        var ids = zone.MonsterIds;
        var group = ids.Where(id => Monster(zone, id).MonsterId == "javali").ToArray();
        var alone = Assert.Single(ids, id => Monster(zone, id).MonsterId == "outro");
        Assert.Equal(3, group.Length);
        var ana = zone.JoinAt(1, "Ana", 10, 11, MonsterTestWorld.Combatant("arqueiro"));

        zone.SetTarget(1, group[1]);
        Advance(zone);

        Assert.All(group, id => Assert.Equal((MonsterState.Chase, (int?)ana), (Monster(zone, id).State, Monster(zone, id).TargetId)));
        Assert.Equal(MonsterState.Wander, Monster(zone, alone).State);
    }

    [Fact]
    public void Group_PassivePointFleesTogether()
    {
        var coelho = MonsterTestWorld.Monster("coelho", MonsterBehavior.Passive, hp: 1000);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "coelho", quantity: 2, radius: 1)], coelho);
        var ana = zone.JoinAt(1, "Ana", 16, 10, MonsterTestWorld.Combatant("arqueiro"));

        zone.SetTarget(1, zone.MonsterIds[0]);
        Advance(zone);

        Assert.All(zone.MonsterIds, id => Assert.Equal((MonsterState.Flee, (int?)ana), (Monster(zone, id).State, Monster(zone, id).TargetId)));
    }

    // Morte e reaparecimento

    [Fact]
    public void Death_DespawnsClearsTargetsAndRespawnsExactlyAfterRespawnMs()
    {
        var javali = MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, hp: 5, respawn: 10000);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "javali")], javali);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(2, "Brann", 19, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);
        zone.SetTarget(2, monster);

        zone.Step();

        // Ana mata (10 de dano em 5 de vida); Brann não chega a golpear um monstro morto.
        Assert.Equal(new EntityDamaged(Player(zone, 1).EntityId, monster, 10, 0), Assert.Single(DamageTo(monster)));
        Assert.Empty(zone.MonsterIds);
        Assert.False(zone.TryGetEntityById(monster, out _));
        Assert.Contains(new EntityDespawned(monster), _sessions.SentTo(1));
        Assert.Contains(new EntityDespawned(monster), _sessions.SentTo(2));
        Assert.Null(Player(zone, 1).TargetId);
        Assert.Null(Player(zone, 2).TargetId);
        Assert.Equal(new[] { TimeSpan.FromMilliseconds(10000) }, Assert.Single(zone.SpawnPoints).PendingRespawns);

        Advance(zone, 9999);
        Assert.Empty(zone.MonsterIds);

        _sessions.Sends.Clear();
        Advance(zone, 1);

        var reborn = Assert.Single(zone.MonsterIds);
        Assert.NotEqual(monster, reborn);
        var info = Monster(zone, reborn);
        Assert.Equal((MonsterState.Wander, 20, 10, 5, 5), (info.State, info.X, info.Y, info.CurrentHp, info.MaxHp));
        Assert.Contains(new EntitySpawned(reborn, "Monstro javali", 20, 10, EntityKind.Monster, 1), _sessions.SentTo(1));
        Assert.Empty(Assert.Single(zone.SpawnPoints).PendingRespawns);
    }

    [Fact]
    public void Respawn_HappensEvenWithoutPlayers()
    {
        var javali = MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, hp: 5, respawn: 3000);
        var zone = Create(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, "javali")], javali);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);
        zone.Step();
        zone.Leave(1);
        Assert.Empty(zone.MonsterIds);

        Advance(zone, 3000);

        Assert.Single(zone.MonsterIds);
    }

    [Fact]
    public void AddCreature_StaysWithoutAiOrRespawn()
    {
        var zone = Create(MonsterTestWorld.Open(40, 20), []);
        var creature = zone.AddCreature(EntityKind.Monster, "Javali", 1, 21, 10, new Valdren.Shared.Stats.CharacterStats(5, 1, 0, 0, 2, 1, 1000, 1, 0, 0));
        zone.JoinAt(1, "Ana", 20, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, creature);

        AdvanceFor(zone, 3000);

        Assert.False(zone.TryGetMonster(creature, out _));
        Assert.True(zone.TryGetEntityById(creature, out var info));
        Assert.Equal((21, 10, 0), (info.X, info.Y, info.CurrentHp));
        Assert.Empty(zone.MonsterIds);
    }

    // Caminho e atividade

    [Fact]
    public void Chase_PathGoesAroundWall()
    {
        var grid = ZoneGrid.FromRows(
        [
            "..........",
            "..........",
            "....#.....",
            "....#.....",
            "....#.....",
            "....#.....",
            "....#.....",
            "....#.....",
        ]);
        var javali = MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, hp: 1000, attack: 11, chase: 20);
        var zone = Create(grid, [MonsterTestWorld.Point(2, 5, "javali")], javali);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 3, 5, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);
        Advance(zone);
        zone.ClearTarget(1);

        // Ana dá a volta pela passagem de cima e para do outro lado da parede.
        void WalkTo(Direction direction, Func<ZoneEntityInfo, bool> arrived)
        {
            zone.SetIntent(1, direction);
            AdvanceUntil(zone, () => arrived(Player(zone, 1)));
            zone.SetIntent(1, Direction.None);
            AdvanceFor(zone, 300);
        }

        var visited = new List<(int X, int Y)>();
        WalkTo(Direction.North, p => p.Y == 1);
        WalkTo(Direction.East, p => p.X == 6);
        WalkTo(Direction.South, p => p.Y == 5);
        for (var t = 0; t < 6000; t += Tick)
        {
            Advance(zone);
            var info = Monster(zone, monster);
            visited.Add((info.X, info.Y));
        }

        var end = Monster(zone, monster);
        Assert.Equal(MonsterState.Chase, end.State);
        Assert.True(end.X >= 5, $"O javali ficou do lado errado da parede, em ({end.X}, {end.Y}).");
        Assert.True(TileDistance.Chebyshev(end.X, end.Y, 6, 5) <= 1);
        Assert.DoesNotContain(visited, t => grid.IsBlocked(t.X, t.Y));
        Assert.NotEmpty(DamageFrom(monster));
    }

    [Fact]
    public void MonsterFarFromEveryPlayer_StaysStill()
    {
        var saqueador = MonsterTestWorld.Monster("saqueador", MonsterBehavior.Aggressive, perception: 5);
        var zone = Create(
            MonsterTestWorld.Open(60, 20),
            [MonsterTestWorld.Point(50, 10, "saqueador"), MonsterTestWorld.Point(10, 10, "perto")],
            saqueador,
            MonsterTestWorld.Monster("perto", MonsterBehavior.Passive));
        var far = Assert.Single(zone.MonsterIds, id => Monster(zone, id).MonsterId == "saqueador");
        var near = Assert.Single(zone.MonsterIds, id => Monster(zone, id).MonsterId == "perto");
        zone.JoinAt(1, "Ana", 5, 5, MonsterTestWorld.Combatant("dk"));

        AdvanceFor(zone, 10000);

        var farInfo = Monster(zone, far);
        Assert.False(farInfo.IsActive);
        Assert.Equal((50, 10, MonsterState.Wander), (farInfo.X, farInfo.Y, farInfo.State));
        Assert.True(Monster(zone, near).IsActive);
        Assert.NotEqual((10, 10), (Monster(zone, near).X, Monster(zone, near).Y));
        Assert.DoesNotContain(_sessions.Sends, s => s.Message is EntityMoved moved && moved.EntityId == far);
    }

    [Fact]
    public void Monster_NeverStepsOnExitTiles()
    {
        // Saída na fileira 9 inteira, logo acima do ponto: o passo de vagar
        // para o norte seria o primeiro sorteado.
        var exit = new ZoneExit(0, 9, 20, 1, "outra", 0, 0);
        var zone = CreateWithExits(
            MonsterTestWorld.Open(20, 20),
            [MonsterTestWorld.Point(10, 10, "coelho")],
            [exit],
            MonsterTestWorld.Monster("coelho", MonsterBehavior.Passive, hp: 1000, chase: 6));
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 10, 14, MonsterTestWorld.Combatant("arqueiro"));

        var visited = new List<(int X, int Y)>();
        for (var t = 0; t < 20000; t += Tick)
        {
            if (t == 6000)
            {
                // Golpe vindo de baixo: a fuga empurra o coelho para a saída.
                zone.SetTarget(1, monster);
            }

            if (t == 6100)
            {
                zone.ClearTarget(1);
            }

            Advance(zone);
            var info = Monster(zone, monster);
            visited.Add((info.X, info.Y));
        }

        Assert.DoesNotContain(visited, t => t.Y == 9);
        Assert.Contains(visited, t => t != (10, 10));
        Assert.Empty(zone.ExitRequests);
    }

    [Fact]
    public void Monster_StepUsesItsOwnDuration()
    {
        var coelho = MonsterTestWorld.Monster("coelho", MonsterBehavior.Passive, step: 400);
        var zone = Create(MonsterTestWorld.Open(20, 20), [MonsterTestWorld.Point(10, 10, "coelho")], coelho);
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 5, 5, MonsterTestWorld.Combatant("dk"));

        AdvanceUntil(zone, () => _sessions.SentTo(1).OfType<EntityMoved>().Any(m => m.EntityId == monster));

        var moved = _sessions.SentTo(1).OfType<EntityMoved>().First(m => m.EntityId == monster);
        Assert.Equal((10, 9, 400), (moved.X, moved.Y, moved.StepDurationMs));
    }

    // Estado do jogador

    [Fact]
    public void PlayerStatus_IsSentInTheSameStepThePlayerTakesDamage()
    {
        var commands = new CommandQueue();
        var accounts = new FakeAccountAuthenticator(commands);
        var characters = new FakeCharacterRequests(commands);
        var gate = new HandshakeGate(_clock, _sessions, accounts, characters);
        var saqueador = MonsterTestWorld.Monster("saqueador", MonsterBehavior.Aggressive, perception: 5);
        var zone = Create(
            MonsterTestWorld.Open(40, 20),
            [MonsterTestWorld.Point(20, 10, "saqueador"), new ZonePoint(2, 2, ZonePointType.Entry, null)],
            saqueador);
        var monster = Assert.Single(zone.MonsterIds);
        var world = new GameWorld([zone], ZoneId, TextWriter.Null);
        var step = new GameStep(commands, gate, world, new RecordingSnapshotSink(), _clock, TestGameData.Real, _sessions);

        void Run()
        {
            _clock.Advance(TimeSpan.FromMilliseconds(Tick));
            step.Run();
        }

        characters.Seed(accounts.IdOf("Ana"), "Ana", ZoneId, 23, 10);
        Assert.True(commands.TryWrite(IncomingCommand.Connected(1)));
        Assert.True(commands.TryWrite(IncomingCommand.Received(1, new ClientHello(Protocol.Version))));
        Assert.True(commands.TryWrite(IncomingCommand.Received(1, new LoginRequest("Ana", FakeAccountAuthenticator.GoodPassword))));
        Run();
        Assert.True(commands.TryWrite(IncomingCommand.Received(1, new EnterWorldRequest("Ana"))));
        Run();
        Assert.True(zone.HasSession(1));

        for (var i = 0; i < 200; i++)
        {
            _sessions.Sends.Clear();
            Run();
            var sent = _sessions.SentTo(1);
            var hit = Array.FindIndex(sent, m => m is EntityDamaged d && d.AttackerId == monster);
            if (hit < 0)
            {
                continue;
            }

            Assert.Contains(1L, world.DamagedSessions);
            var status = Array.FindIndex(sent, m => m is PlayerStatus);
            Assert.True(status > hit, "O PlayerStatus não saiu depois do dano no mesmo passo.");
            Assert.Equal(110, ((PlayerStatus)sent[status]).CurrentHp);
            Assert.True(step.Online.TryGet(1, out var character));
            Assert.Equal(110, character.Vitals.CurrentHp);
            return;
        }

        Assert.Fail("O saqueador não atacou.");
    }
}
