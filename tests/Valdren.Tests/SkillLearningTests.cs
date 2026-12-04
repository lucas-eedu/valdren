using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Skills;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Aprender skill com o mestre de classe (ver
/// <c>docs/tecnico/mestres-e-barra-de-skills.md</c>): a regra pura
/// <see cref="SkillLearning"/>, a ação <c>ensinar-skill</c> na zona sem rede
/// (com o Bram, mestre do DK, e as skills reais) e o caminho pelo
/// <see cref="GameStep"/> até a cópia de salvamento.
/// </summary>
public class SkillLearningTests
{
    private const string ZoneId = "zona-dos-mestres";
    private const int Tick = 50;
    private const int BramX = 10;
    private const int BramY = 10;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    private static SkillData Real(string id) =>
        TestGameData.Real.TryGetSkill(id, out var skill) ? skill : throw new ArgumentException(id, nameof(id));

    // Regra pura

    [Fact]
    public void Check_ValidRequest_IsAccepted()
    {
        Assert.Null(SkillLearning.Check(Real("talho-firme"), "dk", 1, [], 3, 3));
        Assert.Null(SkillLearning.Check(Real("postura-de-muralha"), "dk", 5, ["talho-firme"], 0, 3));
        Assert.Null(SkillLearning.Check(Real("talho-firme"), "dk", 1, null, 0, 3));
    }

    [Fact]
    public void Check_EachReason()
    {
        Assert.Equal(SkillLearnRejectReason.UnknownSkill, SkillLearning.Check(null, "dk", 30, [], 0, 3));
        Assert.Equal(SkillLearnRejectReason.OutOfRange, SkillLearning.Check(Real("talho-firme"), "dk", 1, [], 4, 3));
        Assert.Equal(SkillLearnRejectReason.WrongClass, SkillLearning.Check(Real("talho-firme"), "mago", 1, [], 0, 3));
        Assert.Equal(SkillLearnRejectReason.WrongClass, SkillLearning.Check(Real("talho-firme"), null, 1, [], 0, 3));
        Assert.Equal(SkillLearnRejectReason.LevelTooLow, SkillLearning.Check(Real("postura-de-muralha"), "dk", 4, [], 0, 3));
        Assert.Equal(
            SkillLearnRejectReason.AlreadyKnown,
            SkillLearning.Check(Real("talho-firme"), "dk", 1, ["talho-firme"], 0, 3));
    }

    [Fact]
    public void Check_FollowsTheDocumentedOrder()
    {
        // Distância vem antes da classe; classe antes do nível; nível antes de já conhecer.
        Assert.Equal(
            SkillLearnRejectReason.OutOfRange,
            SkillLearning.Check(Real("pancada-de-escudo"), "mago", 1, ["pancada-de-escudo"], 9, 3));
        Assert.Equal(
            SkillLearnRejectReason.WrongClass,
            SkillLearning.Check(Real("pancada-de-escudo"), "mago", 1, ["pancada-de-escudo"], 0, 3));
        Assert.Equal(
            SkillLearnRejectReason.LevelTooLow,
            SkillLearning.Check(Real("pancada-de-escudo"), "dk", 9, ["pancada-de-escudo"], 0, 3));
    }

    [Fact]
    public void Check_AlreadyKnown_ComparesIdsExactly()
    {
        Assert.Null(SkillLearning.Check(Real("talho-firme"), "dk", 1, ["Talho-Firme"], 0, 3));
    }

    // Na zona

    /// <summary>Zona aberta de 80×20, não segura, com o Bram em (10, 10) e uma entrada em (2, 2).</summary>
    private Zone CreateZone() =>
        Zone.FromMap(
            ZoneId,
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(80, 20),
                [
                    new ZonePoint(BramX, BramY, ZonePointType.Npc, "mestre-bram"),
                    new ZonePoint(2, 2, ZonePointType.Entry, "entrada"),
                ]),
            _clock,
            _sessions,
            ids: _ids,
            random: new FixedCombatRandom(10),
            gameData: TestGameData.Real,
            behaviorRandom: new FixedCombatRandom(0));

    private static PlayerCombatant Combatant(string classId, int level = 1, int? hp = null, params string[] learned)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, level);
        return new PlayerCombatant(level, stats, Vitals.FromStats(stats, hp), cls.BasicAttack, cls.Id, LearnedSkills: learned);
    }

    private static int Bram(Zone zone) => Assert.Single(zone.NpcEntityIds);

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    private static IReadOnlyList<string> Learned(Zone zone, long sessionId)
    {
        Assert.True(zone.TryGetLearnedSkills(sessionId, out var learned));
        return learned;
    }

    [Fact]
    public void Bram_ShowsTheDkSkillsExceptTheStartingOneToTheDk_AndOnlyGoodbyeToOtherClasses()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));
        zone.JoinAt(2, "Lia", 11, 10, Combatant("mago"));

        zone.Interact(1, Bram(zone));
        zone.Interact(2, Bram(zone));

        // Desde a #230, o Talho Firme (skill inicial do DK) não é oferecido.
        Assert.Equal(
            [
                "Aprender Postura de Muralha (nível 5).",
                "Aprender Pancada de Escudo (nível 10).",
                "Até logo.",
            ],
            Assert.Single(Sent<DialogShown>(1)).Choices);
        Assert.Equal(["Até logo."], Assert.Single(Sent<DialogShown>(2)).Choices);
    }

    [Fact]
    public void Learn_Success_AddsTheSkillSendsSkillLearnedAndClosesTheDialog()
    {
        var zone = CreateZone();
        var bram = Bram(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk", level: 5));
        zone.JoinAt(2, "Bia", 11, 10, Combatant("dk", level: 5));
        zone.Interact(1, bram);
        _sessions.Sends.Clear();

        zone.ChooseDialogOption(1, 0);

        Assert.Equal(
            new IServerMessage[] { new SkillLearned("postura-de-muralha"), new DialogClosed(bram) },
            _sessions.SentTo(1));
        Assert.Empty(_sessions.SentTo(2));
        Assert.Equal(["postura-de-muralha"], Learned(zone, 1));
        Assert.Empty(Learned(zone, 2));
        Assert.False(zone.TryGetOpenDialog(1, out _));

        // O passo seguinte expõe o aprendizado (os pedidos chegam antes do passo); o outro, não.
        zone.Step();
        Assert.Equal([new LearnedSkillEvent(1, "postura-de-muralha")], zone.LearnedSkills);
        zone.Step();
        Assert.Empty(zone.LearnedSkills);
    }

    [Fact]
    public void Learn_ThenUseSkill_InTheSameSession_IsAccepted()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk", level: 10));
        var javali = zone.AddCreature(EntityKind.Monster, "Javali", 2, 13, 10, new CharacterStats(100, 1, 5, 0, 2, 1, 2000, 1, 0, 0));

        zone.UseSkill(1, Real("pancada-de-escudo"), "pancada-de-escudo", javali);
        zone.Step();
        Assert.Equal(SkillRejectReason.UnknownSkill, Assert.Single(Sent<SkillRejected>(1)).Reason);

        zone.Interact(1, Bram(zone));
        zone.ChooseDialogOption(1, 1);
        zone.UseSkill(1, Real("pancada-de-escudo"), "pancada-de-escudo", javali);
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        zone.Step();

        Assert.Single(Sent<SkillRejected>(1));
        Assert.Equal("pancada-de-escudo", Assert.Single(Sent<SkillUsed>(1)).SkillId);
    }

    [Fact]
    public void Learn_LevelTooLow_IsRejectedAndKeepsTheDialogOnTheSameNode()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk", level: 4));
        zone.Interact(1, Bram(zone));
        _sessions.Sends.Clear();

        zone.ChooseDialogOption(1, 0);

        Assert.Equal(
            new IServerMessage[] { new SkillLearnRejected("postura-de-muralha", SkillLearnRejectReason.LevelTooLow) },
            _sessions.SentTo(1));
        Assert.Empty(Learned(zone, 1));
        Assert.True(zone.TryGetOpenDialog(1, out var open));
        Assert.Equal("bram-inicio", open.NodeId);
        zone.Step();
        Assert.Empty(zone.LearnedSkills);
    }

    [Fact]
    public void Learn_AlreadyKnown_IsRejected()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk", level: 5, learned: "postura-de-muralha"));
        zone.Interact(1, Bram(zone));

        zone.ChooseDialogOption(1, 0);

        Assert.Equal(
            new SkillLearnRejected("postura-de-muralha", SkillLearnRejectReason.AlreadyKnown),
            Assert.Single(Sent<SkillLearnRejected>(1)));
        Assert.Equal(["postura-de-muralha"], Learned(zone, 1));
        Assert.Empty(Sent<DialogClosed>(1));
    }

    [Fact]
    public void Learn_WrongClass_IsRejected_WhenTheActionRunsForAnotherClass()
    {
        // O mago não vê as escolhas do Bram; a ação, chamada direto, recusa pela classe.
        var zone = CreateZone();
        zone.JoinAt(1, "Lia", 12, 10, Combatant("mago"));
        Assert.True(DialogActionRegistry.Default.TryGet(DialogActionIds.TeachSkill, out var teach));
        var choice = new DialogChoiceData("Aprender", ActionId: DialogActionIds.TeachSkill, SkillId: "talho-firme");

        Assert.False(teach(new DialogActionContext(zone, 1, Bram(zone), choice)));

        Assert.Equal(
            new SkillLearnRejected("talho-firme", SkillLearnRejectReason.WrongClass),
            Assert.Single(Sent<SkillLearnRejected>(1)));
        Assert.Empty(Learned(zone, 1));
    }

    [Fact]
    public void Learn_ActionCalledWithTheMasterFar_IsOutOfRange()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 14, 10, Combatant("dk"));

        Assert.False(zone.TeachSkill(1, Bram(zone), "talho-firme"));

        Assert.Equal(
            new SkillLearnRejected("talho-firme", SkillLearnRejectReason.OutOfRange),
            Assert.Single(Sent<SkillLearnRejected>(1)));
        Assert.Empty(Learned(zone, 1));
    }

    [Fact]
    public void Learn_UnknownSkill_IsRejected()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));

        Assert.False(zone.TeachSkill(1, Bram(zone), "nao-existe"));
        Assert.False(zone.TeachSkill(1, Bram(zone), null));

        Assert.Equal(
            [
                new SkillLearnRejected("nao-existe", SkillLearnRejectReason.UnknownSkill),
                new SkillLearnRejected(string.Empty, SkillLearnRejectReason.UnknownSkill),
            ],
            Sent<SkillLearnRejected>(1));
    }

    [Fact]
    public void Learn_DeadOrOutsideTheZone_IsIgnoredWithoutAnswer()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk", hp: 0));
        _sessions.Sends.Clear();

        Assert.False(zone.TeachSkill(1, Bram(zone), "talho-firme"));
        Assert.False(zone.TeachSkill(99, Bram(zone), "talho-firme"));

        Assert.Empty(_sessions.Sends);
        Assert.Empty(Learned(zone, 1));
    }

    [Fact]
    public void DialogFlow_InteractFar_IsOutOfRange_AndWalkingAwayClosesWithoutLearning()
    {
        var zone = CreateZone();
        var bram = Bram(zone);
        zone.JoinAt(1, "Ana", 14, 10, Combatant("dk"));

        zone.Interact(1, bram);
        Assert.Equal(DialogRejectReason.OutOfRange, Assert.Single(Sent<DialogRejected>(1)).Reason);

        zone.JoinAt(2, "Bia", 13, 10, Combatant("dk"));
        zone.Interact(2, bram);
        zone.SetIntent(2, Direction.East);
        _clock.Advance(TimeSpan.FromMilliseconds(Tick));
        zone.Step();
        Assert.Contains(new DialogClosed(bram), _sessions.SentTo(2));

        zone.ChooseDialogOption(2, 0);

        Assert.Equal(DialogRejectReason.NoDialogOpen, Assert.Single(Sent<DialogRejected>(2)).Reason);
        Assert.Empty(Sent<SkillLearned>(2));
        Assert.Empty(Learned(zone, 2));
    }

    [Fact]
    public void LearnedSkills_GoAlongOnTheZoneChange()
    {
        var zone = CreateZone();
        var other = new Zone("outra-zona", MonsterTestWorld.Open(20, 20), 1, 1, _clock, _sessions, ids: _ids);
        var ana = zone.JoinAt(1, "Ana", 12, 10, Combatant("dk", level: 5));
        zone.Interact(1, Bram(zone));
        zone.ChooseDialogOption(1, 0);

        Assert.True(zone.TryGetTransferState(1, out var combat, out var lastCombatAt, out var skills));
        Assert.Equal(["postura-de-muralha"], combat!.LearnedSkills);
        zone.Leave(1);
        other.Arrive(1, ana, "Ana", 3, 3, inCombat: false, combat, lastCombatAt, skills);

        Assert.Equal(["postura-de-muralha"], Learned(other, 1));
    }

    // Pelo passo do ciclo

    [Fact]
    public void GameStep_SendsLearnedSkillsOnEnter_AndTheLearnedSkillGoesToTheSnapshot()
    {
        var commands = new CommandQueue();
        var accounts = new FakeAccountAuthenticator(commands);
        var characters = new FakeCharacterRequests(commands);
        var gate = new HandshakeGate(_clock, _sessions, accounts, characters);
        var zone = CreateZone();
        var world = new GameWorld([zone], ZoneId, TextWriter.Null);
        var saver = new RecordingSnapshotSink();
        var step = new GameStep(commands, gate, world, saver, _clock, TestGameData.Real, _sessions);

        void Send(IMessage message) => Assert.True(commands.TryWrite(IncomingCommand.Received(1, message)));
        void Run()
        {
            _clock.Advance(TimeSpan.FromMilliseconds(Tick));
            step.Run();
        }

        // O Seed não passa pelo CharacterService: entra sem nenhuma skill.
        characters.Seed(accounts.IdOf("Ana"), "Ana", ZoneId, 12, 10, level: 5);
        Assert.True(commands.TryWrite(IncomingCommand.Connected(1)));
        Send(new ClientHello(Protocol.Version));
        Send(new LoginRequest("Ana", FakeAccountAuthenticator.GoodPassword));
        Run();
        Send(new EnterWorldRequest("Ana"));
        Run();

        var sent = _sessions.SentTo(1);
        var status = Array.FindIndex(sent, m => m is PlayerStatus);
        Assert.Equal(new KarmaChanged(0), sent[status + 1]);
        Assert.Equal(new LearnedSkills([]), sent[status + 2]);

        Send(new InteractWithEntity(Bram(zone)));
        Send(new ChooseDialogOption(0));
        Run();

        Assert.Contains(new SkillLearned("postura-de-muralha"), _sessions.SentTo(1));
        Assert.True(step.Online.TryGet(1, out var online));
        Assert.Equal(["postura-de-muralha"], online.LearnedSkills);

        // Sem salvar na hora: a cópia sai no gatilho de sempre (aqui, ao desconectar).
        Assert.Empty(saver.Submitted);
        Assert.True(commands.TryWrite(IncomingCommand.Disconnected(1, "saiu")));
        Run();
        Assert.Equal(["postura-de-muralha"], Assert.Single(saver.Submitted).LearnedSkills);
    }

    [Fact]
    public void GameStep_LearnAndDisconnectInTheSameStep_StillSavesTheSkill()
    {
        var commands = new CommandQueue();
        var accounts = new FakeAccountAuthenticator(commands);
        var characters = new FakeCharacterRequests(commands);
        var gate = new HandshakeGate(_clock, _sessions, accounts, characters);
        var zone = CreateZone();
        var world = new GameWorld([zone], ZoneId, TextWriter.Null);
        var saver = new RecordingSnapshotSink();
        var step = new GameStep(commands, gate, world, saver, _clock, TestGameData.Real, _sessions);

        void Send(IMessage message) => Assert.True(commands.TryWrite(IncomingCommand.Received(1, message)));

        characters.Seed(accounts.IdOf("Ana"), "Ana", ZoneId, 12, 10, level: 10, learnedSkills: ["postura-de-muralha"]);
        Assert.True(commands.TryWrite(IncomingCommand.Connected(1)));
        Send(new ClientHello(Protocol.Version));
        Send(new LoginRequest("Ana", FakeAccountAuthenticator.GoodPassword));
        step.Run();
        Send(new EnterWorldRequest("Ana"));
        step.Run();
        Assert.Contains(new LearnedSkills(["postura-de-muralha"]), _sessions.SentTo(1));

        Send(new InteractWithEntity(Bram(zone)));
        Send(new ChooseDialogOption(1));
        Assert.True(commands.TryWrite(IncomingCommand.Disconnected(1, "saiu")));
        step.Run();

        Assert.Equal(["pancada-de-escudo", "postura-de-muralha"], Assert.Single(saver.Submitted).LearnedSkills);
    }
}
