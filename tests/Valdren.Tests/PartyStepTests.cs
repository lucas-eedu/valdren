using Valdren.Server;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.Parties;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Grupo na zona e no passo do ciclo, sem rede nem banco (ver
/// <c>docs/tecnico/grupo.md</c>): divisão da experiência do abate só com quem
/// está perto, vivo e na zona; <c>derrotar</c> e quedas de item de missão
/// para cada elegível; comandos de grupo, desconexão, estado a cada segundo
/// e o grupo intacto depois de morte e renascimento.
/// </summary>
public class PartyStepTests
{
    private const string Field = "campo";
    private const string Town = "vila";
    private const string Stone = "pedra-com-marca";
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private static DateTimeOffset Now { get; } = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private IServerMessage[] SentTo(long id) => _sessions.SentTo(id);

    private T[] Sent<T>(long id) => SentTo(id).OfType<T>().ToArray();

    private static MonsterData Javali(int hp = 10, int experience = 100, string id = "javali") =>
        MonsterTestWorld.Monster(id, MonsterBehavior.Defensive, hp: hp) with { Experience = experience };

    // Zona com grupos falsos

    /// <summary>Grupos fixos para a zona: cada sessão listada vê a lista toda.</summary>
    private sealed class FixedParties(params long[][] parties) : IPartyLookup
    {
        public IReadOnlyList<long> MembersOf(long sessionId) =>
            parties.FirstOrDefault(p => p.Contains(sessionId)) ?? [];
    }

    [Fact]
    public void Zone_Kill_SplitsOnlyWithLivingMembersInRange()
    {
        // Javali no ponto (20, 10). Bia a 30 tiles (no limite), Cael a 31,
        // Dora morta ao lado, a sessão 6 fora da zona e Eli perto, mas fora do grupo.
        var zone = Zone.FromMap(
            Field,
            MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), [MonsterTestWorld.Point(20, 10, "javali")]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: MonsterTestWorld.Data(Javali()),
            behaviorRandom: new FixedCombatRandom(0));
        zone.SetParties(new FixedParties([3, 1, 4, 6, 2]));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 21, 10, MonsterTestWorld.Combatant("dk"));
        var bia = zone.JoinAt(2, "Bia", 50, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(3, "Cael", 51, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(4, "Dora", 22, 10, MonsterTestWorld.Combatant("dk", hp: 0));
        zone.JoinAt(5, "Eli", 19, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);

        zone.Step();

        // 2 elegíveis: ⌊100 × 110 / 100⌋ / 2 = 55, quem recebe primeiro e depois a ordem do grupo.
        Assert.Equal(
            [new MonsterKill(1, ana, monster, "javali", 1, 55, 2), new MonsterKill(2, bia, monster, "javali", 1, 55, 2)],
            zone.Kills);
    }

    /// <summary>
    /// Bônus de grupo da zona (#239): com 2 elegíveis numa zona de +30, cada um
    /// recebe ⌊⌊100 × 140 / 100⌋ / 2⌋ = 70; na mesma zona sem bônus, os 55 de hoje.
    /// </summary>
    [Theory]
    [InlineData(30, 70L)]
    [InlineData(0, 55L)]
    public void Zone_Kill_InGroup_AddsTheZonePartyBonus(int zoneBonus, long expectedShare)
    {
        var zone = Zone.FromMap(
            Field,
            MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), [MonsterTestWorld.Point(20, 10, "javali")])
                with { PartyBonus = new ZonePartyBonus(zoneBonus, 50) },
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: MonsterTestWorld.Data(Javali()),
            behaviorRandom: new FixedCombatRandom(0));
        Assert.Equal(new ZonePartyBonus(zoneBonus, 50), zone.PartyBonus);
        zone.SetParties(new FixedParties([1, 2]));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 21, 10, MonsterTestWorld.Combatant("dk"));
        var bia = zone.JoinAt(2, "Bia", 22, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);

        zone.Step();

        Assert.Equal(
            [new MonsterKill(1, ana, monster, "javali", 1, expectedShare, 2), new MonsterKill(2, bia, monster, "javali", 1, expectedShare, 2)],
            zone.Kills);
    }

    /// <summary>Solo numa zona com bônus de grupo: a experiência é a base, sem bônus.</summary>
    [Fact]
    public void Zone_Kill_Solo_InZoneWithPartyBonus_IsTheBase()
    {
        var zone = Zone.FromMap(
            Field,
            MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), [MonsterTestWorld.Point(20, 10, "javali")])
                with { PartyBonus = new ZonePartyBonus(30, 50) },
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: MonsterTestWorld.Data(Javali()),
            behaviorRandom: new FixedCombatRandom(0));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);

        zone.Step();

        Assert.Equal(new MonsterKill(1, ana, monster, "javali", 1, 100), Assert.Single(zone.Kills));
    }

    [Fact]
    public void Zone_Kill_WithoutParty_IsTheSoloKill()
    {
        var zone = Zone.FromMap(
            Field,
            MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), [MonsterTestWorld.Point(20, 10, "javali")]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: MonsterTestWorld.Data(Javali()),
            behaviorRandom: new FixedCombatRandom(0));
        zone.SetParties(new FixedParties([2, 3]));
        var monster = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 21, 10, MonsterTestWorld.Combatant("dk"));
        zone.JoinAt(2, "Bia", 22, 10, MonsterTestWorld.Combatant("dk"));
        zone.SetTarget(1, monster);

        zone.Step();

        Assert.Equal(new MonsterKill(1, ana, monster, "javali", 1, 100), Assert.Single(zone.Kills));
        Assert.Equal(1, zone.Kills[0].PartySize);
    }

    [Fact]
    public void Zone_DefeatAndDrops_ForEachEligibleMemberWithTheQuest()
    {
        // Rato de teste em (20, 10); sorteio 10 < 50: a pedra cai para quem precisa.
        var zone = Zone.FromMap(
            "zona-de-missoes",
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(80, 20),
                [new ZonePoint(1, 1, ZonePointType.Entry, null), new ZonePoint(20, 10, ZonePointType.Monster, "rato-de-teste")]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: TestQuests.Data,
            behaviorRandom: new FixedCombatRandom(0));
        zone.SetParties(new FixedParties([1, 2, 3]));
        var (ana, anaLog, anaBag) = QuestPlayer(true);
        var (bia, biaLog, biaBag) = QuestPlayer(true);
        var (cael, _, caelBag) = QuestPlayer(false);
        var (eli, eliLog, eliBag) = QuestPlayer(true);
        zone.JoinAt(1, "Ana", 19, 10, ana);
        zone.JoinAt(2, "Bia", 21, 10, bia);
        zone.JoinAt(3, "Cael", 22, 10, cael);
        zone.JoinAt(4, "Eli", 18, 10, eli);
        _sessions.Sends.Clear();

        _clock.Advance(TimeSpan.FromMilliseconds(1500));
        zone.Step();
        zone.SetTarget(1, Assert.Single(zone.MonsterIds));
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        zone.Step();
        Assert.Empty(zone.MonsterIds);

        foreach (var (id, log, bag) in new[] { (1L, anaLog, anaBag), (2L, biaLog, biaBag) })
        {
            Assert.True(log.TryGetProgress("teste-derrotar", out var defeat));
            Assert.Equal([1], defeat);
            Assert.Equal(1, bag.CountOf(Stone));
            Assert.Equal(
                new IServerMessage[]
                {
                    new QuestProgress("teste-derrotar", 0, 1),
                    new InventorySlotChanged(0, Stone, 1),
                    new QuestProgress("teste-coletar", 0, 1),
                },
                SentTo(id).Where(m => m is QuestProgress or InventorySlotChanged).ToArray());
        }

        // Cael (sem as missões) não ganha pedra; Eli (fora do grupo) não avança.
        Assert.Equal(0, caelBag.CountOf(Stone));
        Assert.Empty(Sent<QuestProgress>(3));
        Assert.True(eliLog.TryGetProgress("teste-derrotar", out var eliDefeat));
        Assert.Equal([0], eliDefeat);
        Assert.Equal(0, eliBag.CountOf(Stone));
        Assert.Empty(Sent<QuestProgress>(4));

        // A ordem das mensagens segue a dos elegíveis: Ana antes de Bia.
        var firstAna = _sessions.Sends.FindIndex(s => s.SessionId == 1 && s.Message is QuestProgress);
        var firstBia = _sessions.Sends.FindIndex(s => s.SessionId == 2 && s.Message is QuestProgress);
        Assert.True(firstAna < firstBia);
    }

    [Fact]
    public void Zone_Drops_FollowEachMembersOwnAutoLoot()
    {
        // Ana com o auto-loot ligado (padrão) e Bia com ele desligado: a pedra
        // de Ana vai ao inventário; a de Bia cai no chão, no tile do rato, e só ela a pega.
        var zone = Zone.FromMap(
            "zona-de-missoes",
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(80, 20),
                [new ZonePoint(1, 1, ZonePointType.Entry, null), new ZonePoint(20, 10, ZonePointType.Monster, "rato-de-teste")]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: TestQuests.Data,
            behaviorRandom: new FixedCombatRandom(0));
        zone.SetParties(new FixedParties([1, 2]));
        var (ana, _, anaBag) = QuestPlayer(true);
        var (bia, _, biaBag) = QuestPlayer(true);
        zone.JoinAt(1, "Ana", 19, 10, ana with { Loot = new LootPreferences() });
        zone.JoinAt(2, "Bia", 21, 10, bia with { Loot = new LootPreferences() });
        Assert.True(zone.SetAutoLoot(2, false));
        _sessions.Sends.Clear();

        _clock.Advance(TimeSpan.FromMilliseconds(1500));
        zone.Step();
        zone.SetTarget(1, Assert.Single(zone.MonsterIds));
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        zone.Step();
        Assert.Empty(zone.MonsterIds);

        Assert.Equal(1, anaBag.CountOf(Stone));
        Assert.Equal([new ItemLooted(Stone, 1, LootDestination.Inventory)], Sent<ItemLooted>(1));
        Assert.Equal(0, biaBag.CountOf(Stone));
        Assert.Equal([new ItemLooted(Stone, 1, LootDestination.GroundAutoLootOff)], Sent<ItemLooted>(2));
        var dropped = Assert.Single(zone.LootIds);
        Assert.True(zone.TryGetLoot(dropped, out var itemId, out var quantity, out var owner));
        Assert.Equal((Stone, 1, 2L), (itemId, quantity, owner));

        zone.Interact(1, dropped);
        Assert.Equal([new GatherRejected(dropped, GatherRejectReason.NotYours)], Sent<GatherRejected>(1));
        Assert.Equal(1, anaBag.CountOf(Stone));

        zone.Interact(2, dropped);
        Assert.Empty(Sent<GatherRejected>(2));
        Assert.Equal(1, biaBag.CountOf(Stone));
        Assert.Empty(zone.LootIds);
    }

    /// <summary>Um DK com inventário e, se pedido, com teste-derrotar e teste-coletar ativas.</summary>
    private static (PlayerCombatant Combat, QuestLog Log, Inventory Inventory) QuestPlayer(bool withQuests)
    {
        Assert.True(TestQuests.Data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        var log = withQuests
            ? new QuestLog([new QuestProgressEntry("teste-derrotar", [0]), new QuestProgressEntry("teste-coletar", [0])])
            : new QuestLog();
        var inventory = new Inventory(TestQuests.Data);
        return (
            new PlayerCombatant(1, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: log, Inventory: inventory),
            log,
            inventory);
    }

    // Mundo e passo do ciclo

    /// <summary>
    /// Mundo com a vila (inicial, segura, entrada em 2,2 e renascimento em 5,5)
    /// e o campo de 80×20 (monstro no ponto 20,10), e o passo do ciclo com os
    /// dados reais (classes e curva).
    /// </summary>
    private sealed class Game
    {
        private readonly PartyStepTests _test;
        private readonly CommandQueue _commands = new();
        private readonly FakeAccountAuthenticator _accounts;
        private readonly FakeCharacterRequests _characters;

        public Game(PartyStepTests test, MonsterData monster, GameData? fieldData = null)
        {
            _test = test;
            _accounts = new FakeAccountAuthenticator(_commands);
            _characters = new FakeCharacterRequests(_commands);
            var gate = new HandshakeGate(test._clock, test._sessions, _accounts, _characters);
            var ids = new EntityIdAllocator();
            TownZone = Zone.FromMap(
                Town,
                MonsterTestWorld.Map(
                    MonsterTestWorld.Open(20, 20),
                    [new ZonePoint(2, 2, ZonePointType.Entry, null), new ZonePoint(5, 5, ZonePointType.Respawn, null)],
                    isSafe: true),
                test._clock,
                test._sessions,
                ids: ids);
            FieldZone = Zone.FromMap(
                Field,
                MonsterTestWorld.Map(
                    MonsterTestWorld.Open(80, 20),
                    [MonsterTestWorld.Point(20, 10, monster.Id), new ZonePoint(2, 2, ZonePointType.Entry, null)]),
                test._clock,
                test._sessions,
                ids: ids,
                random: new FixedCombatRandom(10),
                gameData: fieldData ?? MonsterTestWorld.Data(monster),
                behaviorRandom: new FixedCombatRandom(0));
            World = new GameWorld([TownZone, FieldZone], Town, TextWriter.Null);
            Step = new GameStep(_commands, gate, World, new RecordingSnapshotSink(), test._clock, TestGameData.Real, test._sessions, utcNow: () => Now);
        }

        public Zone TownZone { get; }

        public Zone FieldZone { get; }

        public GameWorld World { get; }

        public GameStep Step { get; }

        public PartyManager Parties => Step.Parties;

        public int Monster => Assert.Single(FieldZone.MonsterIds);

        public void Send(long id, IMessage message) =>
            Assert.True(_commands.TryWrite(IncomingCommand.Received(id, message)));

        public void Disconnect(long id) =>
            Assert.True(_commands.TryWrite(IncomingCommand.Disconnected(id, "teste")));

        public void Run(int milliseconds = Tick)
        {
            _test._clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
            Step.Run();
        }

        /// <summary>Entra com o personagem (DK) criado na hora.</summary>
        public void Enter(
            long id,
            string name,
            string zoneId = Field,
            int x = 21,
            int y = 10,
            int? hp = null,
            IReadOnlyList<QuestProgressEntry>? activeQuests = null)
        {
            _characters.Seed(_accounts.IdOf(name), name, zoneId, x, y, hp, null, activeQuests: activeQuests);
            Assert.True(_commands.TryWrite(IncomingCommand.Connected(id)));
            Send(id, new ClientHello(Protocol.Version));
            Send(id, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword));
            Run();
            Send(id, new EnterWorldRequest(name));
            Run();
        }

        public int EntityOf(long id)
        {
            Assert.True(World.TryGetZoneOf(id, out var zone));
            Assert.True(zone.TryGetEntity(id, out var info));
            return info.EntityId;
        }

        public OnlineCharacter Character(long id)
        {
            Assert.True(Step.Online.TryGet(id, out var character));
            return character;
        }

        /// <summary>O primeiro convida cada um dos outros por entidade (mesma zona) e eles aceitam.</summary>
        public void Form(params long[] members)
        {
            foreach (var member in members.Skip(1))
            {
                Send(members[0], new PartyInvite(EntityOf(member), null));
                Run();
                Send(member, new PartyInviteResponse(true));
                Run();
            }
        }
    }

    private PartyMemberState Member(Game game, long id, string name, string zone, int x, int y, int level = 1) =>
        new(game.EntityOf(id), name, "dk", level, 1000, 1000, zone, x, y);

    [Fact]
    public void Step_InviteByEntityAndAccept_SendsTheStateToBoth()
    {
        var game = new Game(this, Javali());
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 25);
        _sessions.Sends.Clear();

        game.Send(1, new PartyInvite(game.EntityOf(2), null));
        game.Run();

        Assert.Equal([new PartyInviteReceived(game.EntityOf(1), "Ana", 30)], Sent<PartyInviteReceived>(2));
        Assert.Empty(Sent<PartyInviteReceived>(1));

        game.Send(2, new PartyInviteResponse(true));
        game.Run();

        var state = new PartyState(
            game.EntityOf(1),
            [Member(game, 1, "Ana", Field, 21, 10), Member(game, 2, "Bia", Field, 25, 10)]);
        Assert.Equal(state, Sent<PartyState>(1).Single());
        Assert.Equal(state, Sent<PartyState>(2).Single());
    }

    [Fact]
    public void Step_InviteByName_AcrossZones_AndStateEverySecond()
    {
        var game = new Game(this, Javali());
        game.Enter(1, "Ana");
        game.Enter(7, "Gil", zoneId: Town, x: 2, y: 2);

        // Por entidade, Gil (na vila) não é achado; pelo nome, sim.
        game.Send(1, new PartyInvite(game.EntityOf(7), null));
        game.Run();
        Assert.Equal([new PartyRejected(PartyRejectReason.TargetNotFound)], Sent<PartyRejected>(1));

        game.Send(1, new PartyInvite(0, "GIL"));
        game.Run();
        game.Send(7, new PartyInviteResponse(true));
        game.Run();
        _sessions.Sends.Clear();

        for (var i = 0; i < 20; i++)
        {
            game.Run();
        }

        var state = new PartyState(
            game.EntityOf(1),
            [Member(game, 1, "Ana", Field, 21, 10), Member(game, 7, "Gil", Town, 2, 2)]);
        Assert.Equal([state], Sent<PartyState>(1));
        Assert.Equal([state], Sent<PartyState>(7));

        for (var i = 0; i < 20; i++)
        {
            game.Run();
        }

        Assert.Equal(2, Sent<PartyState>(1).Length);
    }

    [Fact]
    public void Step_InviteExpires_After30Seconds()
    {
        var game = new Game(this, Javali());
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 25);
        game.Send(1, new PartyInvite(game.EntityOf(2), null));
        game.Run();
        _sessions.Sends.Clear();

        game.Run(30000);

        Assert.Equal([new PartyInviteAnswered("Bia", PartyInviteOutcome.Expired)], Sent<PartyInviteAnswered>(1));
        Assert.Equal([new PartyInviteAnswered("Ana", PartyInviteOutcome.Expired)], Sent<PartyInviteAnswered>(2));

        game.Send(2, new PartyInviteResponse(true));
        game.Run();
        Assert.Equal([new PartyRejected(PartyRejectReason.NoInvite)], Sent<PartyRejected>(2));
        Assert.Empty(game.Parties.MembersOf(1));
    }

    [Fact]
    public void Step_DeclineKickPromoteAndLeave_ByMessages()
    {
        var game = new Game(this, Javali());
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 23);
        game.Enter(3, "Cael", x: 24);
        game.Enter(4, "Dora", x: 25);
        game.Form(1, 2, 3);

        game.Send(1, new PartyInvite(game.EntityOf(4), null));
        game.Run();
        game.Send(4, new PartyInviteResponse(false));
        game.Run();
        Assert.Equal([new PartyInviteAnswered("Dora", PartyInviteOutcome.Declined)], Sent<PartyInviteAnswered>(1));

        // Bia (membro comum) não expulsa; Ana expulsa Bia.
        game.Send(2, new PartyKick(game.EntityOf(3)));
        game.Run();
        Assert.Equal([new PartyRejected(PartyRejectReason.NotLeader)], Sent<PartyRejected>(2));
        game.Send(1, new PartyKick(game.EntityOf(2)));
        game.Run();
        Assert.Equal([new PartyLeft(PartyLeftReason.Kicked)], Sent<PartyLeft>(2));
        Assert.Equal([1L, 3L], game.Parties.MembersOf(1));

        // Ana passa a liderança a Cael e sai: o grupo de dois se desfaz.
        game.Send(1, new PartyPromote(game.EntityOf(3)));
        game.Run();
        Assert.Equal(3L, game.Parties.LeaderOf(1));
        _sessions.Sends.Clear();
        game.Send(1, new PartyLeave());
        game.Run();
        Assert.Equal([new PartyLeft(PartyLeftReason.Left)], Sent<PartyLeft>(1));
        Assert.Equal([new PartyLeft(PartyLeftReason.Disbanded)], Sent<PartyLeft>(3));
        Assert.Equal(0, game.Parties.PartyCount);
    }

    [Fact]
    public void Step_Disconnect_LeavesThePartyInTheSameStep()
    {
        var game = new Game(this, Javali());
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 23);
        game.Enter(3, "Cael", x: 24);
        game.Enter(4, "Dora", x: 25);
        game.Form(1, 2, 3);
        game.Send(3, new PartyInvite(0, "dora"));
        game.Send(1, new PartyInvite(game.EntityOf(4), null));
        game.Run();
        Assert.True(game.Parties.HasPendingInvite(4));
        _sessions.Sends.Clear();

        // Ana (líder) cai: Bia vira líder; o convite de Ana para Dora some.
        game.Disconnect(1);
        game.Run();

        var state = new PartyState(
            game.EntityOf(2),
            [Member(game, 2, "Bia", Field, 23, 10), Member(game, 3, "Cael", Field, 24, 10)]);
        Assert.Equal(state, Sent<PartyState>(2).First());
        Assert.Equal(state, Sent<PartyState>(3).First());
        Assert.Equal([2L, 3L], game.Parties.MembersOf(2));
        Assert.False(game.Parties.HasPendingInvite(4));
        Assert.False(game.Step.Online.TryGetByName("Ana", out _, out _));

        game.Send(4, new PartyInviteResponse(true));
        game.Run();
        Assert.Equal([new PartyRejected(PartyRejectReason.NoInvite)], Sent<PartyRejected>(4));
    }

    [Fact]
    public void Step_Kill_SharesTheExperienceOnlyWithMembersNearby()
    {
        var game = new Game(this, Javali(experience: 100));
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 25);
        game.Enter(3, "Cael", x: 60);
        game.Enter(4, "Dora", zoneId: Town, x: 2, y: 2);
        game.Enter(5, "Eli", x: 22);
        game.Form(1, 2, 3);
        game.Send(1, new PartyInvite(0, "Dora"));
        game.Run();
        game.Send(4, new PartyInviteResponse(true));
        game.Run();
        Assert.Equal(4, game.Parties.MembersOf(1).Count);
        var monster = game.Monster;
        _sessions.Sends.Clear();

        game.Send(1, new SelectTarget(monster));
        game.Run();

        // Ana e Bia: 55 cada (2 elegíveis). Cael longe, Dora em outra zona e Eli fora do grupo: nada.
        Assert.Equal([new ExperienceGained(55, monster)], Sent<ExperienceGained>(1));
        Assert.Equal([new ExperienceGained(55, monster)], Sent<ExperienceGained>(2));
        Assert.Empty(Sent<ExperienceGained>(3));
        Assert.Empty(Sent<ExperienceGained>(4));
        Assert.Empty(Sent<ExperienceGained>(5));
        Assert.Equal((55L, 55L, 0L), (game.Character(1).Experience, game.Character(2).Experience, game.Character(3).Experience));
    }

    [Fact]
    public void Step_Kill_DeadMemberGetsNothing()
    {
        var game = new Game(this, Javali(experience: 100));
        game.Enter(1, "Ana");
        game.Enter(2, "Bia", x: 25);
        game.Form(1, 2);
        game.Character(2).Vitals.TakeDamage(100000);
        var monster = game.Monster;
        _sessions.Sends.Clear();

        game.Send(1, new SelectTarget(monster));
        game.Run();

        // Bia morta não é elegível: Ana fica com o abate inteiro.
        Assert.Equal([new ExperienceGained(100, monster)], Sent<ExperienceGained>(1));
        Assert.Empty(Sent<ExperienceGained>(2));
    }

    [Fact]
    public void Step_Kill_QuestDefeat_AdvancesForEachMember()
    {
        // Um coelho-de-chifre de teste (10 de vida) com as missões reais: o
        // derrotar da coelhos-dos-pastos conta para os dois membros perto.
        var rabbit = Javali(id: "coelho-de-chifre");
        var real = TestGameData.Real;
        var data = new GameData(real.Classes, [rabbit], real.Levels, items: real.Items, quests: real.Quests);
        var game = new Game(this, rabbit, data);
        QuestProgressEntry[] active = [new("coelhos-dos-pastos", [0])];
        game.Enter(1, "Ana", activeQuests: active);
        game.Enter(2, "Bia", x: 25, activeQuests: active);
        game.Enter(3, "Cael", x: 23);
        game.Form(1, 2, 3);
        _sessions.Sends.Clear();

        game.Send(1, new SelectTarget(game.Monster));
        game.Run();

        Assert.Equal([new QuestProgress("coelhos-dos-pastos", 0, 1)], Sent<QuestProgress>(1));
        Assert.Equal([new QuestProgress("coelhos-dos-pastos", 0, 1)], Sent<QuestProgress>(2));
        Assert.Empty(Sent<QuestProgress>(3));
        Assert.True(game.Character(2).Quests.TryGetProgress("coelhos-dos-pastos", out var progress));
        Assert.Equal([1], progress);
    }

    [Fact]
    public void Step_PartySurvivesDeathRespawnAndZoneChange()
    {
        var game = new Game(this, Javali(hp: 1000));
        game.Enter(1, "Ana", hp: 5);
        game.Enter(2, "Bia", x: 30);
        game.Form(1, 2);

        game.Send(1, new SelectTarget(game.Monster));
        game.Run();
        Assert.True(game.Character(1).Vitals.IsDead);
        Assert.Equal([1L, 2L], game.Parties.MembersOf(2));

        game.Send(1, new RespawnRequest());
        game.Run();
        Assert.True(game.TownZone.HasSession(1));
        Assert.Equal([1L, 2L], game.Parties.MembersOf(2));
        Assert.Equal(1L, game.Parties.LeaderOf(2));
        _sessions.Sends.Clear();

        game.Run(1000);

        var state = Sent<PartyState>(2).Single();
        Assert.Equal(game.EntityOf(1), state.LeaderEntityId);
        Assert.Equal((Town, 5, 5, 1000), (state.Members[0].ZoneId, state.Members[0].X, state.Members[0].Y, state.Members[0].HpPermille));
    }

    [Fact]
    public void Step_PartyState_HasVitalsInPermille()
    {
        var game = new Game(this, Javali());
        game.Enter(1, "Ana", hp: 60);
        game.Enter(2, "Bia", x: 25);
        _sessions.Sends.Clear();
        game.Form(1, 2);

        // DK nível 1: vida 120 (60 = 500 ‰), mana 30 cheia.
        var ana = Sent<PartyState>(2).Last().Members[0];
        Assert.Equal(("Ana", "dk", 1, 500, 1000), (ana.Name, ana.ClassId, ana.Level, ana.HpPermille, ana.MpPermille));
    }
}
