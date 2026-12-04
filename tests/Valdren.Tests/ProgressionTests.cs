using Valdren.Server;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Experiência, subida de nível, morte e renascimento, sem rede: zonas e
/// passo do ciclo reais, rede num <see cref="RecordingSessionControl"/>, dano
/// fixo (o DK nível 1 tira 10 e o arqueiro nível 1 tira 12 dos monstros de
/// teste; os monstros de teste tiram 10 do DK nível 1) e a curva real de
/// <c>data/levels.json</c> (150 para o 2, 400 para o 3, 750 para o 4).
/// </summary>
public class ProgressionTests
{
    private const string Field = "campo";
    private const string Town = "vila";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private static DateTimeOffset Now { get; } = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    // Zona sozinha

    private Zone CreateZone(params MonsterData[] monsters) =>
        Zone.FromMap(
            Field,
            MonsterTestWorld.Map(MonsterTestWorld.Open(40, 20), [MonsterTestWorld.Point(20, 10, monsters[0].Id)]),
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

    private void AdvanceUntil(Zone zone, Func<bool> condition, int maxMilliseconds = 20000)
    {
        for (var t = 0; t < maxMilliseconds && !condition(); t += Tick)
        {
            Advance(zone);
        }

        Assert.True(condition(), "A condição não aconteceu no tempo esperado.");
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

    private static MonsterData Javali(int hp, int experience = 10) =>
        MonsterTestWorld.Monster("javali", MonsterBehavior.Defensive, hp: hp) with { Experience = experience };

    [Fact]
    public void Kill_GoesToThePlayerWithMostDamageNotTheLastHit()
    {
        var zone = CreateZone(Javali(23));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 19, 10, MonsterTestWorld.Combatant("arqueiro"));
        zone.JoinAt(2, "Brann", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);
        zone.SetTarget(2, monster);

        // Ana tira 12 e Brann 10 (sobra 1); Ana para, e Brann dá o último golpe.
        zone.Step();
        Assert.Equal(1, Monster(zone, monster).CurrentHp);
        Assert.Empty(zone.Kills);
        zone.ClearTarget(1);
        AdvanceUntil(zone, () => zone.Kills.Count > 0);

        Assert.Equal(new MonsterKill(1, ana, monster, "javali", 1, 10), Assert.Single(zone.Kills));
    }

    [Fact]
    public void Kill_TieGoesToWhoHitFirst()
    {
        var zone = CreateZone(Javali(20));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 19, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(2, "Brann", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);
        zone.SetTarget(2, monster);

        zone.Step();

        Assert.Equal(new MonsterKill(1, ana, monster, "javali", 1, 10), Assert.Single(zone.Kills));
    }

    [Fact]
    public void Kill_PlayerWhoLeftTheZone_DoesNotReceive()
    {
        var zone = CreateZone(Javali(23));
        var monster = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 19, 10, MonsterTestWorld.Combatant("arqueiro"));
        var brann = zone.JoinAt(2, "Brann", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);
        zone.SetTarget(2, monster);
        zone.Step();
        zone.Leave(1);

        AdvanceUntil(zone, () => zone.Kills.Count > 0);

        Assert.Equal(new MonsterKill(2, brann, monster, "javali", 1, 10), Assert.Single(zone.Kills));
    }

    [Fact]
    public void Kill_DeadPlayer_DoesNotReceive()
    {
        // O javali (23 de vida) persegue Brann; Ana (arqueiro com 10 de vida)
        // causa mais dano que Brann, mas morre para o lobo agressivo ao lado
        // dela no mesmo passo. O último golpe de Brann dá o abate a ele.
        var javali = Javali(23);
        var lobo = MonsterTestWorld.Monster("lobo", MonsterBehavior.Aggressive, perception: 3, hp: 1000);
        var zone = Zone.FromMap(
            Field,
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(40, 20),
                [MonsterTestWorld.Point(20, 10, "javali"), MonsterTestWorld.Point(16, 10, "lobo")]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: MonsterTestWorld.Data(javali, lobo),
            behaviorRandom: new FixedCombatRandom(0));
        var boar = Assert.Single(zone.MonsterIds, id => Monster(zone, id).MonsterId == "javali");
        var brann = zone.JoinAt(2, "Brann", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(1, "Ana", 17, 10, MonsterTestWorld.Combatant("arqueiro", hp: 10));
        zone.SetTarget(2, boar);
        zone.SetTarget(1, boar);

        zone.Step();

        // Brann 10, Ana 12: sobra 1 de vida; Ana morreu no mesmo passo.
        Assert.Equal(1, Monster(zone, boar).CurrentHp);
        Assert.Equal([1L], zone.Deaths);
        Assert.Empty(zone.Kills);

        AdvanceUntil(zone, () => zone.Kills.Count > 0);

        Assert.Equal(new MonsterKill(2, brann, boar, "javali", 1, 10), Assert.Single(zone.Kills));
    }

    [Fact]
    public void Death_PlayerStopsAndMonstersForgetHim()
    {
        var zone = CreateZone(Javali(1000));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 19, 10, MonsterTestWorld.Combatant("dk", hp: 5));
        zone.JoinAt(2, "Brann", 25, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetIntent(1, Direction.None);
        zone.SetTarget(1, monster);

        zone.Step();

        Assert.Equal([1L], zone.Deaths);
        var info = Player(zone, 1);
        Assert.Equal((0, Direction.None, (int?)null), (info.CurrentHp!.Value, info.Intent, info.TargetId));
        Assert.Equal(MonsterState.Return, Monster(zone, monster).State);
        Assert.Null(Monster(zone, monster).TargetId);

        // Ana e Brann recebem o EntityDied depois do dano.
        var toAna = _sessions.SentTo(1);
        var hit = Array.FindIndex(toAna, m => m is EntityDamaged d && d.TargetId == ana);
        Assert.True(hit >= 0 && Array.IndexOf(toAna, new EntityDied(ana)) > hit);
        Assert.Contains(new EntityDied(ana), _sessions.SentTo(2));

        // Morto não anda, não escolhe alvo e não ataca.
        _sessions.Sends.Clear();
        zone.SetIntent(1, Direction.East);
        zone.SetTarget(1, monster);
        for (var i = 0; i < 40; i++)
        {
            Advance(zone);
        }

        info = Player(zone, 1);
        Assert.Equal((19, 10, Direction.None, (int?)null), (info.X, info.Y, info.Intent, info.TargetId));
        Assert.DoesNotContain(_sessions.SentTo(1), m => m is EntityDamaged d && d.AttackerId == ana);
        Assert.Empty(zone.Deaths);
    }

    [Fact]
    public void Death_FleeingMonsterAlsoForgetsTheDeadPlayer()
    {
        var coelho = MonsterTestWorld.Monster("coelho", MonsterBehavior.Passive, hp: 1000);
        var javali = Javali(1000);
        var zone = Zone.FromMap(
            Field,
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(40, 20),
                [MonsterTestWorld.Point(20, 10, "javali"), MonsterTestWorld.Point(19, 12, "coelho")]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: MonsterTestWorld.Data(javali, coelho),
            behaviorRandom: new FixedCombatRandom(0));
        var boar = Assert.Single(zone.MonsterIds, id => Monster(zone, id).MonsterId == "javali");
        var rabbit = Assert.Single(zone.MonsterIds, id => Monster(zone, id).MonsterId == "coelho");
        zone.JoinAt(1, "Ana", 19, 11, MonsterTestWorld.Combatant("dk", hp: 15));

        zone.SetTarget(1, rabbit);
        zone.Step();
        Assert.Equal(MonsterState.Flee, Monster(zone, rabbit).State);
        zone.SetTarget(1, boar);
        AdvanceUntil(zone, () => Player(zone, 1).CurrentHp == 0);

        Assert.Null(Monster(zone, rabbit).TargetId);
        Assert.NotEqual(MonsterState.Flee, Monster(zone, rabbit).State);
        Assert.Null(Monster(zone, boar).TargetId);
    }

    [Fact]
    public void DeadPlayer_SeenLater_ComesAsSpawnedThenDied()
    {
        var zone = CreateZone(Javali(1000));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 19, 10, MonsterTestWorld.Combatant("dk", hp: 5));
        zone.SetTarget(1, monster);
        zone.Step();
        Assert.Equal(0, Player(zone, 1).CurrentHp);

        zone.JoinAt(2, "Brann", 25, 10, MonsterTestWorld.Combatant("dk"));

        var toBrann = _sessions.SentTo(2);
        var spawned = Array.FindIndex(toBrann, m => m is EntitySpawned s && s.EntityId == ana);
        Assert.True(spawned >= 0);
        Assert.Equal(TestAppearance.Empty(ana), toBrann[spawned + 1]);
        Assert.Equal(new EntityDied(ana), toBrann[spawned + 2]);
    }

    // Mundo e passo do ciclo

    /// <summary>
    /// Mundo com a vila (inicial, segura, entrada em 2,2 e renascimento em 5,5)
    /// e o campo (monstro no ponto 20,10, entrada em 2,2), e o passo do ciclo
    /// com os dados reais (classes e curva).
    /// </summary>
    private sealed class Game
    {
        private readonly ProgressionTests _test;
        private readonly CommandQueue _commands = new();
        private readonly FakeAccountAuthenticator _accounts;
        private readonly FakeCharacterRequests _characters;

        public Game(ProgressionTests test, MonsterData monster, bool townHasRespawn = true)
        {
            _test = test;
            _accounts = new FakeAccountAuthenticator(_commands);
            _characters = new FakeCharacterRequests(_commands);
            var gate = new HandshakeGate(test._clock, test._sessions, _accounts, _characters);
            var ids = new EntityIdAllocator();
            ZonePoint[] townPoints = townHasRespawn
                ? [new ZonePoint(2, 2, ZonePointType.Entry, null), new ZonePoint(5, 5, ZonePointType.Respawn, null)]
                : [new ZonePoint(2, 2, ZonePointType.Entry, null)];
            Town = Zone.FromMap(
                ProgressionTests.Town,
                MonsterTestWorld.Map(MonsterTestWorld.Open(20, 20), townPoints, isSafe: true),
                test._clock,
                test._sessions,
                ids: ids);
            Field = Zone.FromMap(
                ProgressionTests.Field,
                MonsterTestWorld.Map(
                    MonsterTestWorld.Open(40, 20),
                    [MonsterTestWorld.Point(20, 10, monster.Id), new ZonePoint(2, 2, ZonePointType.Entry, null)]),
                test._clock,
                test._sessions,
                ids: ids,
                random: new FixedCombatRandom(10),
                gameData: MonsterTestWorld.Data(monster),
                behaviorRandom: new FixedCombatRandom(0));
            World = new GameWorld([Town, Field], ProgressionTests.Town, TextWriter.Null);
            Step = new GameStep(_commands, gate, World, Saver, test._clock, TestGameData.Real, test._sessions, utcNow: () => Now);
        }

        public Zone Town { get; }

        public Zone Field { get; }

        public GameWorld World { get; }

        public GameStep Step { get; }

        public RecordingSnapshotSink Saver { get; } = new();

        public int Monster => Assert.Single(Field.MonsterIds);

        public void Send(long id, IMessage message) =>
            Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

        public void Run(int milliseconds = Tick)
        {
            _test._clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
            Step.Run();
        }

        /// <summary>Entra com o personagem (DK) criado na hora; devolve o id do personagem.</summary>
        public long Enter(
            long id,
            string name,
            string zoneId = ProgressionTests.Field,
            int x = 21,
            int y = 10,
            int? hp = null,
            int level = 1,
            IReadOnlyList<EquipmentEntry>? equipment = null)
        {
            var characterId = _characters.Seed(
                _accounts.IdOf(name), name, zoneId, x, y, hp, null, level: level, equipment: equipment);
            Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
            Send(id, new ClientHello(Protocol.Version));
            Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
            Run();
            Send(id, new EnterWorldRequest(name));
            Run();
            return characterId;
        }

        public OnlineCharacter Character(long id)
        {
            Assert.True(Step.Online.TryGet(id, out var character));
            return character;
        }

        public void SetExperience(long id, long experience)
        {
            var character = Character(id);
            character.SetProgress(character.Level, experience, character.Stats);
        }
    }

    private IServerMessage[] SentTo(long id) => _sessions.SentTo(id);

    private PlayerStatus LastStatus(long id) => SentTo(id).OfType<PlayerStatus>().Last();

    [Fact]
    public void Game_KillGivesExperienceAndStatusInTheSameStep()
    {
        var game = new Game(this, Javali(10));
        game.Enter(1, "Ana");
        var monster = game.Monster;
        _sessions.Sends.Clear();

        game.Send(1, new SelectTarget(monster));
        game.Run();

        var sent = SentTo(1);
        var gained = Array.IndexOf(sent, new ExperienceGained(10, monster));
        var status = Array.FindIndex(sent, m => m is PlayerStatus);
        Assert.True(gained >= 0 && status > gained);
        Assert.Equal((1, 10L), (((PlayerStatus)sent[status]).Level, ((PlayerStatus)sent[status]).Experience));
        Assert.Equal(10, game.Character(1).Experience);
        Assert.Empty(game.Saver.Submitted);
    }

    [Fact]
    public void Game_KillAgainstMonsterFarBelow_GivesReducedExperience()
    {
        // DK nível 7 contra monstro nível 1 (6 abaixo): 10 % de 20 = 2.
        var game = new Game(this, Javali(10, experience: 20));
        game.Enter(1, "Ana", level: 7);
        var monster = game.Monster;

        game.Send(1, new SelectTarget(monster));
        game.Run();

        Assert.Contains(new ExperienceGained(2, monster), SentTo(1));
        Assert.Equal(2, game.Character(1).Experience);
    }

    [Fact]
    public void Game_LevelUp_RecalculatesStatsFillsVitalsAnnouncesAndSaves()
    {
        var game = new Game(this, Javali(10));
        var anaId = game.Enter(1, "Ana", hp: 50);
        game.Enter(2, "Brann", x: 23, y: 10);
        game.SetExperience(1, 145);
        Assert.True(game.Field.TryGetEntity(1, out var ana));
        _sessions.Sends.Clear();

        game.Send(1, new SelectTarget(game.Monster));
        game.Run();

        // 145 + 10 = 155: sobe para o 2 com 5. DK nível 2: vida 134, mana 33.
        Assert.Equal(new PlayerStatus(2, 5, 134, 134, 33, 33, 15, 3, 13, 8, 1500, 1, 23, 6), LastStatus(1));
        var toAna = SentTo(1);
        Assert.True(Array.FindIndex(toAna, m => m is ExperienceGained) < Array.IndexOf(toAna, new EntityLevelUp(ana.EntityId, 2)));
        Assert.Contains(new EntityLevelUp(ana.EntityId, 2), SentTo(2));
        Assert.True(game.Field.TryGetEntity(1, out ana));
        Assert.Equal((2, 134, 134), (ana.Level, ana.CurrentHp!.Value, ana.MaxHp!.Value));
        Assert.Equal(
            new CharacterSnapshot(anaId, Field, 21, 10, 2, 5, 134, 33, Now, [], []),
            Assert.Single(game.Saver.Submitted));

        // Quem passa a ver Ana depois recebe o nível novo.
        game.Enter(3, "Cael", x: 24, y: 10);
        Assert.Contains(new EntitySpawned(ana.EntityId, "Ana", 21, 10, EntityKind.Player, 2), SentTo(3));
    }

    [Fact]
    public void Game_LevelUp_KeepsTheEquipmentBonuses()
    {
        var game = new Game(this, Javali(10));
        game.Enter(1, "Ana", equipment: [new EquipmentEntry(EquipmentSlot.Chest, "gibao-de-tharn")]);
        game.SetExperience(1, 145);
        _sessions.Sends.Clear();

        game.Send(1, new SelectTarget(game.Monster));
        game.Run();

        // DK nível 2 (vida 134, defesa física 13) mais o gibão (+10 de vida, +2 de defesa física).
        Assert.Equal(new PlayerStatus(2, 5, 144, 144, 33, 33, 15, 3, 15, 8, 1500, 1, 23, 6), LastStatus(1));
    }

    [Fact]
    public void Game_BigGain_GoesUpManyLevelsAtOnce()
    {
        var game = new Game(this, Javali(10, experience: 1400));
        game.Enter(1, "Ana");
        Assert.True(game.Field.TryGetEntity(1, out var ana));

        game.Send(1, new SelectTarget(game.Monster));
        game.Run();

        // 150 + 400 + 750 = 1300 até o 4; sobram 100. DK nível 4: vida 162, mana 39.
        Assert.Equal(new PlayerStatus(4, 100, 162, 162, 39, 39, 21, 5, 19, 12, 1500, 1, 29, 8), LastStatus(1));
        Assert.Contains(new EntityLevelUp(ana.EntityId, 4), SentTo(1));
        Assert.Single(SentTo(1).OfType<EntityLevelUp>());
    }

    [Fact]
    public void Game_AtLevel30_ExperienceStaysZeroAndNothingIsSent()
    {
        var game = new Game(this, Javali(10, experience: 5000));
        game.Enter(1, "Ana", level: 30);
        _sessions.Sends.Clear();

        game.Send(1, new SelectTarget(game.Monster));
        game.Run();

        Assert.DoesNotContain(SentTo(1), m => m is ExperienceGained or EntityLevelUp);
        Assert.Equal((30, 0L), (game.Character(1).Level, game.Character(1).Experience));
    }

    [Fact]
    public void Game_Death_LosesThePercentSendsExperienceLostAndSaves()
    {
        var game = new Game(this, Javali(1000));
        var anaId = game.Enter(1, "Ana", hp: 5);
        game.SetExperience(1, 100);
        _sessions.Sends.Clear();

        game.Send(1, new SelectTarget(game.Monster));
        game.Run();

        // Nível 1: 10 % de 150 = 15.
        Assert.Contains(new ExperienceLost(15), SentTo(1));
        Assert.Equal((1, 85L, 0), (LastStatus(1).Level, LastStatus(1).Experience, LastStatus(1).CurrentHp));
        Assert.Equal(
            new CharacterSnapshot(anaId, Field, 21, 10, 1, 85, 0, 30, Now, [], []),
            Assert.Single(game.Saver.Submitted));
        Assert.Equal(MonsterState.Return, game.Field.TryGetMonster(game.Monster, out var info) ? info.State : MonsterState.Dead);
    }

    [Theory]
    [InlineData(1, 0L, 0L)]
    [InlineData(1, 10L, 0L)]
    [InlineData(2, 300L, 260L)]
    public void Game_Death_NeverGoesNegativeNorDownALevel(int level, long experience, long expected)
    {
        var game = new Game(this, Javali(1000));
        game.Enter(1, "Ana", hp: 5, level: level);
        game.SetExperience(1, experience);

        game.Send(1, new SelectTarget(game.Monster));
        game.Run();

        Assert.Equal((level, expected), (game.Character(1).Level, game.Character(1).Experience));
        Assert.Contains(new ExperienceLost(experience - expected), SentTo(1));
    }

    [Fact]
    public void Game_DeadPlayer_DoesNotRegenNorWalk()
    {
        var game = new Game(this, Javali(1000));
        game.Enter(1, "Ana", hp: 5);
        game.Send(1, new SelectTarget(game.Monster));
        game.Run();
        Assert.True(game.Character(1).Vitals.IsDead);
        _sessions.Sends.Clear();

        game.Send(1, new MoveIntent(Direction.East));
        for (var i = 0; i < 5; i++)
        {
            game.Run(1000);
        }

        Assert.Equal(0, game.Character(1).Vitals.CurrentHp);
        Assert.Empty(SentTo(1).OfType<PlayerStatus>());
        Assert.True(game.Field.TryGetEntity(1, out var ana));
        Assert.Equal((21, 10), (ana.X, ana.Y));
    }

    [Fact]
    public void Game_Respawn_GoesToTownRespawnPointFullOutOfCombatAndSaves()
    {
        var game = new Game(this, Javali(1000));
        var anaId = game.Enter(1, "Ana", hp: 5);
        game.Enter(2, "Brann", x: 23, y: 10);
        Assert.True(game.Field.TryGetEntity(1, out var before));
        game.Send(1, new SelectTarget(game.Monster));
        game.Run();
        Assert.True(game.Character(1).Vitals.IsDead);
        game.Saver.Submitted.Clear();
        _sessions.Sends.Clear();

        game.Send(1, new RespawnRequest());
        game.Run();

        Assert.False(game.Field.HasSession(1));
        Assert.True(game.Town.TryGetEntity(1, out var ana));
        Assert.Equal((before.EntityId, 5, 5, false, (int?)null), (ana.EntityId, ana.X, ana.Y, ana.InCombat, ana.TargetId));
        Assert.Equal((120, 120), (ana.CurrentHp!.Value, ana.MaxHp!.Value));
        Assert.Equal(new ZoneChange(Town, 5, 5), SentTo(1)[0]);
        Assert.Contains(new EntitySpawned(ana.EntityId, "Ana", 5, 5), SentTo(1));
        Assert.Contains(new EntityDespawned(ana.EntityId), SentTo(2));
        Assert.Equal((120, 30), (LastStatus(1).CurrentHp, LastStatus(1).CurrentMp));
        Assert.Equal(new CharacterSnapshot(anaId, Town, 5, 5, 1, 0, 120, 30, Now, [], []), Assert.Single(game.Saver.Submitted));
    }

    [Fact]
    public void Game_RespawnWhileAlive_IsIgnored()
    {
        var game = new Game(this, Javali(1000));
        game.Enter(1, "Ana");
        _sessions.Sends.Clear();

        game.Send(1, new RespawnRequest());
        game.Run();

        Assert.True(game.Field.TryGetEntity(1, out var ana));
        Assert.Equal((21, 10), (ana.X, ana.Y));
        Assert.Empty(SentTo(1));
        Assert.Empty(game.Saver.Submitted);
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void Game_Respawn_WithoutRespawnPointUsesTheEntry()
    {
        var game = new Game(this, Javali(1000), townHasRespawn: false);
        game.Enter(1, "Ana", hp: 5);
        game.Send(1, new SelectTarget(game.Monster));
        game.Run();

        game.Send(1, new RespawnRequest());
        game.Run();

        Assert.True(game.Town.TryGetEntity(1, out var ana));
        Assert.Equal((2, 2, 120), (ana.X, ana.Y, ana.CurrentHp!.Value));
    }

    [Fact]
    public void Game_Respawn_InsideTheStartZoneItself()
    {
        var game = new Game(this, Javali(1000));
        var world = game.World;
        world.JoinAt(9, "Dora", Town, 10, 10, MonsterTestWorld.Combatant("dk", hp: 0));
        Assert.True(game.Town.TryGetEntity(9, out var before));

        Assert.True(world.Respawn(9));

        Assert.True(game.Town.TryGetEntity(9, out var after));
        Assert.Equal((before.EntityId, 5, 5, 120), (after.EntityId, after.X, after.Y, after.CurrentHp!.Value));
        Assert.False(world.Respawn(9));
    }

    [Fact]
    public void Game_EnterWithZeroHp_AppearsAtRespawnPointFull()
    {
        var game = new Game(this, Javali(1000));
        var anaId = game.Enter(1, "Ana", hp: 0);

        Assert.True(game.Town.TryGetEntity(1, out var ana));
        Assert.Equal((5, 5, 120), (ana.X, ana.Y, ana.CurrentHp!.Value));
        Assert.Equal((120, 30), (LastStatus(1).CurrentHp, LastStatus(1).CurrentMp));
        Assert.DoesNotContain(SentTo(1), m => m is ExperienceLost or EntityDied);
        Assert.Empty(game.Saver.Submitted);
        Assert.True(anaId > 0);
    }

    [Fact]
    public void Game_MonsterDroppedTheDeadPlayerAndAttacksNoMore()
    {
        var game = new Game(this, Javali(1000));
        game.Enter(1, "Ana", hp: 5);
        game.Send(1, new SelectTarget(game.Monster));
        game.Run();
        _sessions.Sends.Clear();

        for (var i = 0; i < 100; i++)
        {
            game.Run();
        }

        Assert.DoesNotContain(SentTo(1), m => m is EntityDamaged);
        Assert.True(game.Field.TryGetMonster(game.Monster, out var info));
        Assert.Null(info.TargetId);
    }
}
