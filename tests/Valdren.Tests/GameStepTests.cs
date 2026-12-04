using Valdren.Server;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Testes do passo do ciclo sem rede nem banco: fila, handshake e zona reais;
/// a rede é um <see cref="RecordingSessionControl"/>, contas e personagens
/// respondem na hora pela fila e as cópias para o salvamento ficam num
/// <see cref="RecordingSnapshotSink"/>.
/// </summary>
public class GameStepTests
{
    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly CommandQueue _commands = new();
    private readonly FakeAccountAuthenticator _accounts;
    private readonly FakeCharacterRequests _characters;
    private readonly RecordingSnapshotSink _saver = new();
    private readonly HandshakeGate _gate;
    private readonly Zone _zone;
    private readonly GameStep _step;

    public GameStepTests()
    {
        // Os falsos respondem na hora, escrevendo o resultado na fila, como os
        // reais fazem ao terminar fora do ciclo.
        _accounts = new FakeAccountAuthenticator(_commands);
        _characters = new FakeCharacterRequests(_commands);
        _gate = new HandshakeGate(_clock, _sessions, _accounts, _characters);
        _zone = new Zone("zona-de-teste", TestZone.Grid, TestZone.EntryX, TestZone.EntryY, _clock, _sessions);
        _step = new GameStep(
            _commands, _gate, new GameWorld([_zone], "zona-de-teste", TextWriter.Null), _saver, _clock,
            TestGameData.Real, _sessions, utcNow: () => Now);
    }

    private static DateTimeOffset Now { get; } = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private void Enqueue(IncomingCommand command) => Assert.True(_commands.TryWrite(command));

    private void Connect(long id) => Enqueue(IncomingCommand.Connected(id));

    private void Send(long id, IMessage message) => Enqueue(IncomingCommand.Received(id, message));

    /// <summary>Versão e login com a conta <paramref name="username"/>.</summary>
    private void Hello(long id, string username, int version = Protocol.Version)
    {
        Send(id, new ClientHello(version));
        Send(id, new LoginRequest(username, FakeAccountAuthenticator.GoodPassword));
    }

    private void Drop(long id) => Enqueue(IncomingCommand.Disconnected(id, "teste"));

    private void Run(int milliseconds = 50)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        _step.Run();
    }

    private void LogIn(long id, string username)
    {
        Connect(id);
        Hello(id, username);
        Run();
    }

    /// <summary>Entra com a conta e com o personagem de mesmo nome (DK nível 1), criado na hora na posição indicada.</summary>
    private long EnterGame(
        long id, string name, string zoneId = "zona-de-teste", int x = 3, int y = 3, int? hp = null, int? mp = null)
    {
        var characterId = _characters.Seed(_accounts.IdOf(name), name, zoneId, x, y, hp, mp);
        LogIn(id, name);
        Send(id, new EnterWorldRequest(name));
        Run();
        return characterId;
    }

    [Fact]
    public void AcceptedLogin_DoesNotJoinZone()
    {
        LogIn(1, "Ana_1");

        Assert.False(_zone.HasSession(1));
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, true, RejectReason.Unknown) },
            _sessions.SentTo(1));
    }

    [Fact]
    public void MoveIntentBeforeEnteringWithCharacter_ClosesConnection()
    {
        LogIn(1, "Ana");

        Send(1, new MoveIntent(Direction.East));
        Run();

        Assert.Single(_sessions.Disconnects);
        Assert.False(_zone.HasSession(1));
        Assert.Equal(0, _step.MessagesReceived);
    }

    [Fact]
    public void EnterWorld_JoinsSavedTileWithCharacterNameAndSendsResultWelcomeThenSpawn()
    {
        _characters.Seed(_accounts.IdOf("conta_da_ana"), "Ana", "zona-de-teste", 5, 4);
        LogIn(1, "conta_da_ana");
        _sessions.Sends.Clear();

        Send(1, new EnterWorldRequest("Ana"));
        Run();

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((5, 4), (entity.X, entity.Y));
        Assert.Equal(
            new IServerMessage[]
            {
                new CharacterResult(CharacterOperation.Enter, true, RejectReason.Unknown),
                new ServerWelcome(1, "zona-de-teste"),
                new EntitySpawned(1, "Ana", 5, 4),
                TestAppearance.Empty(1),
                FullDkLevel1,
                new KarmaChanged(0),
                new LearnedSkills([]),
                new InventoryState(30, []),
                new ActionBarState([]),
                new ActiveQuests([]),
            },
            _sessions.SentTo(1));
        Assert.Equal(1, _step.Online.Count);
        Assert.Equal(0, _step.MessagesReceived);
    }

    /// <summary>Estado do DK nível 1 com vida e mana cheias, pelos dados provisórios.</summary>
    private static PlayerStatus FullDkLevel1 { get; } = new(1, 0, 120, 120, 30, 30, 12, 2, 10, 6, 1500, 3, 20, 5);

    private PlayerStatus[] StatusSentTo(long id) => _sessions.SentTo(id).OfType<PlayerStatus>().ToArray();

    [Fact]
    public void EnterWorld_SendsPlayerStatusAfterWelcome()
    {
        EnterGame(1, "Ana");

        var sent = _sessions.SentTo(1);
        var welcome = Array.FindIndex(sent, m => m is ServerWelcome);
        var status = Array.FindIndex(sent, m => m is PlayerStatus);
        Assert.True(welcome >= 0 && status > welcome);
        Assert.Equal(FullDkLevel1, Assert.Single(StatusSentTo(1)));
    }

    [Fact]
    public void EnterWorld_SavedHpAndMpAboveMax_AreCut()
    {
        EnterGame(1, "Ana", hp: 999, mp: 500);

        Assert.Equal(FullDkLevel1, Assert.Single(StatusSentTo(1)));
    }

    [Fact]
    public void EnterWorld_ZeroHp_EntersAtRespawnPointWithFullHpAndMp()
    {
        // A zona de teste não tem ponto de renascimento: vale o ponto de entrada.
        EnterGame(1, "Ana", x: 5, y: 4, hp: 0, mp: 10);

        Assert.Equal(FullDkLevel1, Assert.Single(StatusSentTo(1)));
        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((TestZone.EntryX, TestZone.EntryY), (entity.X, entity.Y));
        Assert.DoesNotContain(_sessions.SentTo(1), m => m is EntityDied or ExperienceLost);
    }

    [Fact]
    public void EnterWorld_ClassMissingFromData_ClosesSessionWithoutJoining()
    {
        _characters.Seed(_accounts.IdOf("Ana"), "Ana", classId: "guerreiro");
        LogIn(1, "Ana");

        Send(1, new EnterWorldRequest("Ana"));
        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(0, _step.Online.Count);
        Assert.Single(_sessions.Disconnects);
        Assert.Empty(StatusSentTo(1));
    }

    [Fact]
    public void Regen_OutOfCombat_GainsRegenTenthsOverTenPerSecondAndSendsStatusEachChange()
    {
        // DK nível 1: vida 2,0/s e mana 0,5/s.
        EnterGame(1, "Ana", hp: 100, mp: 20);
        _sessions.Sends.Clear();

        Run(1000);
        Assert.Equal((102, 20), Vitals(Assert.Single(StatusSentTo(1))));

        Run(1000);
        Assert.Equal((104, 21), Vitals(StatusSentTo(1)[^1]));

        for (var i = 0; i < 8; i++)
        {
            Run(1000);
        }

        Assert.Equal((120, 25), Vitals(StatusSentTo(1)[^1]));
        Assert.Equal(10, StatusSentTo(1).Length);
    }

    [Fact]
    public void Regen_InCombat_GainsAQuarterWithFractionsAccumulated()
    {
        // DK nível 1 em combate: vida 0,5/s e mana 0,125/s.
        EnterGame(1, "Ana", hp: 100, mp: 20);
        _zone.SetInCombat(1, true);
        _sessions.Sends.Clear();

        Run(1000);
        Assert.Empty(StatusSentTo(1));

        Run(1000);
        Assert.Equal((101, 20), Vitals(Assert.Single(StatusSentTo(1))));

        // O estado em combate dura 5 s depois do último combate: renova a cada pulso.
        for (var i = 0; i < 6; i++)
        {
            _zone.SetInCombat(1, true);
            Run(1000);
        }

        Assert.Equal((104, 21), Vitals(StatusSentTo(1)[^1]));
    }

    [Fact]
    public void Regen_SmallStepsWithoutPulse_SendNothing()
    {
        EnterGame(1, "Ana", hp: 100, mp: 20);
        _sessions.Sends.Clear();

        // A entrada já andou 100 ms; o pulso vem a 1 s do início.
        for (var i = 0; i < 17; i++)
        {
            Run();
        }

        Assert.Empty(StatusSentTo(1));
        Run();
        Assert.Single(StatusSentTo(1));
        Run();
        Assert.Single(StatusSentTo(1));
    }

    [Fact]
    public void Regen_FullHpAndMp_SendsNothing()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        for (var i = 0; i < 5; i++)
        {
            Run(1000);
        }

        Assert.Empty(StatusSentTo(1));
    }

    [Fact]
    public void Regen_StopsAtMaxAndThenSendsNothing()
    {
        EnterGame(1, "Ana", hp: 119, mp: 30);
        _sessions.Sends.Clear();

        Run(1000);
        Assert.Equal((120, 30), Vitals(Assert.Single(StatusSentTo(1))));

        Run(1000);
        Run(1000);
        Assert.Single(StatusSentTo(1));
    }

    [Fact]
    public void Snapshot_CarriesCurrentHpAndMp()
    {
        var anaId = EnterGame(1, "Ana", hp: 100, mp: 20);
        Run(1000);

        Drop(1);
        Run();

        Assert.Equal(
            new CharacterSnapshot(anaId, "zona-de-teste", 3, 3, 1, 0, 102, 20, Now, [], []),
            Assert.Single(_saver.Submitted));
    }

    [Fact]
    public void RegenInterval_IsOneSecond()
    {
        Assert.Equal(TimeSpan.FromSeconds(1), GameStep.RegenInterval);
    }

    private static (int Hp, int Mp) Vitals(PlayerStatus status) => (status.CurrentHp, status.CurrentMp);

    [Fact]
    public void ListCreateAndEnter_FlowThroughTheQueue()
    {
        LogIn(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new ListCharactersRequest());
        Run();
        var empty = Assert.IsType<CharacterList>(Assert.Single(_sessions.SentTo(1)));
        Assert.Empty(empty.Characters);

        Send(1, new CreateCharacterRequest("Ana", "mago", TestAppearance.Other));
        Run();
        Send(1, new ListCharactersRequest());
        Run();
        Send(1, new EnterWorldRequest("ANA"));
        Run();

        var sent = _sessions.SentTo(1);
        Assert.Equal(new CharacterResult(CharacterOperation.Create, true, RejectReason.Unknown), sent[1]);
        var list = Assert.IsType<CharacterList>(sent[2]);
        var summary = Assert.Single(list.Characters);
        Assert.Equal("Ana", summary.Name);
        Assert.Equal(TestAppearance.Other, summary.Look);
        Assert.Equal(new CharacterResult(CharacterOperation.Enter, true, RejectReason.Unknown), sent[3]);
        Assert.True(_zone.HasSession(1));

        // A aparência escolhida chega ao mundo no EntityAppearance do próprio jogador.
        Assert.Equal(TestAppearance.Other, sent.OfType<EntityAppearance>().First().Look);
    }

    [Fact]
    public void CreateWithInvalidAppearance_RespondsInvalidAppearanceAndKeepsSelecting()
    {
        LogIn(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new CreateCharacterRequest("Ana", "mago", new CharacterLook("masculino", "pele-clara", "penteado-liso", "cabelo-azul")));
        Run();
        Send(1, new ListCharactersRequest());
        Run();

        var sent = _sessions.SentTo(1);
        Assert.Equal(new CharacterResult(CharacterOperation.Create, false, RejectReason.InvalidAppearance), sent[0]);
        Assert.Empty(Assert.IsType<CharacterList>(sent[1]).Characters);
    }

    [Fact]
    public void EnterWithMissingCharacter_DoesNotJoinZone()
    {
        LogIn(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new EnterWorldRequest("Ninguem"));
        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(
            new IServerMessage[] { new CharacterResult(CharacterOperation.Enter, false, RejectReason.CharacterNotFound) },
            _sessions.SentTo(1));
    }

    [Fact]
    public void WrongPassword_DoesNotJoinZone()
    {
        Connect(1);
        Send(1, new ClientHello(Protocol.Version));
        Send(1, new LoginRequest("Ana", FakeAccountAuthenticator.WrongPassword));

        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(
            new IServerMessage[] { new AccountResult(AccountOperation.Login, false, RejectReason.InvalidCredentials) },
            _sessions.SentTo(1));
    }

    [Fact]
    public void SecondPlayer_IsAnnouncedToTheFirst()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        EnterGame(2, "Brann");

        Assert.Equal(
            new IServerMessage[] { new EntitySpawned(2, "Brann", 3, 3), TestAppearance.Empty(2) },
            _sessions.SentTo(1));
        Assert.Equal(2, _zone.Count);
    }

    [Fact]
    public void Disconnected_SavesFinalPositionThenLeavesZoneAndOthersReceiveDespawn()
    {
        EnterGame(1, "Ana");
        var brannId = EnterGame(2, "Brann");
        Send(2, new MoveIntent(Direction.East));
        Run();
        _sessions.Sends.Clear();

        Drop(2);
        Run();

        Assert.False(_zone.HasSession(2));
        Assert.Equal(new IServerMessage[] { new EntityDespawned(2) }, _sessions.SentTo(1));
        Assert.Equal(
            new CharacterSnapshot(brannId, "zona-de-teste", 4, 3, 1, 0, 120, 30, Now, [], []),
            Assert.Single(_saver.Submitted));
        Assert.Equal(1, _step.Online.Count);
    }

    [Fact]
    public void DisconnectedWithoutCharacter_SavesNothing()
    {
        LogIn(1, "Ana");

        Drop(1);
        Run();

        Assert.Empty(_saver.Submitted);
    }

    [Fact]
    public void PeriodicSave_SubmitsEveryCharacterEachMinute()
    {
        var anaId = EnterGame(1, "Ana");
        var brannId = EnterGame(2, "Brann", x: 5, y: 5);

        // As duas entradas acima já andaram 200 ms (quatro passos de 50 ms).
        Run(59_700);
        Assert.Empty(_saver.Submitted);

        Run(100);
        Assert.Equal(
            new[] { (anaId, 3, 3), (brannId, 5, 5) },
            _saver.Submitted.Select(s => (s.CharacterId, s.X, s.Y)).OrderBy(s => s.CharacterId).ToArray());

        _saver.Submitted.Clear();
        Run(59_000);
        Assert.Empty(_saver.Submitted);
        Run(1_000);
        Assert.Equal(2, _saver.Submitted.Count);
    }

    [Fact]
    public void CharacterSaveInterval_IsOneMinute()
    {
        Assert.Equal(TimeSpan.FromSeconds(60), GameStep.CharacterSaveInterval);
    }

    [Fact]
    public void SnapshotAll_SubmitsEveryCharacterInGame()
    {
        EnterGame(1, "Ana");
        EnterGame(2, "Brann");
        LogIn(3, "Cael");

        Assert.Equal(2, _step.SnapshotAll());
        Assert.Equal(2, _saver.Submitted.Count);
    }

    [Fact]
    public void MoveIntent_ReachesZoneAndMovesInTheSameStep()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new MoveIntent(Direction.East));
        Run();

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((4, 3), (entity.X, entity.Y));
        Assert.Equal(Direction.East, entity.Intent);
        Assert.Equal(new IServerMessage[] { new EntityMoved(1, 4, 3, 250) }, _sessions.SentTo(1));
        Assert.Equal(1, _step.MessagesReceived);
    }

    [Fact]
    public void SelectTargetAndClearTarget_ReachZoneAndAttackInTheSameStep()
    {
        var javali = _zone.AddCreature(
            EntityKind.Monster, "Javali", 2, 4, 3, new CharacterStats(100, 10, 5, 5, 2, 1, 2000, 1, 0, 0));
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new SelectTarget(javali));
        Run();

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal(javali, entity.TargetId);
        var damaged = Assert.Single(_sessions.SentTo(1).OfType<EntityDamaged>());
        Assert.Equal((entity.EntityId, javali), (damaged.AttackerId, damaged.TargetId));
        Assert.Equal(1, _step.MessagesReceived);

        Send(1, new ClearTarget());
        Run();

        Assert.True(_zone.TryGetEntity(1, out entity));
        Assert.Null(entity.TargetId);
        Assert.Equal(2, _step.MessagesReceived);
    }

    [Fact]
    public void DialogRequests_ReachTheZoneOfTheSession()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new InteractWithEntity(9999));
        Send(1, new ChooseDialogOption(0));
        Run();

        Assert.Equal(
            new IServerMessage[]
            {
                new DialogRejected(DialogRejectReason.InvalidTarget),
                new DialogRejected(DialogRejectReason.NoDialogOpen),
            },
            _sessions.SentTo(1).OfType<DialogRejected>().ToArray());
        Assert.Equal(2, _step.MessagesReceived);
    }

    [Fact]
    public void SelectTarget_InvalidEntity_IsIgnored()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new SelectTarget(9999));
        Send(1, new SelectTarget(1));
        Run();

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Null(entity.TargetId);
        Assert.Empty(_sessions.Disconnects);
    }

    [Fact]
    public void EnterWorld_SpawnCarriesCharacterLevel()
    {
        _characters.Seed(_accounts.IdOf("Ana"), "Ana", level: 5);
        LogIn(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new EnterWorldRequest("Ana"));
        Run();

        Assert.Contains(new EntitySpawned(1, "Ana", 3, 3, EntityKind.Player, 5), _sessions.SentTo(1));
        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal(5, entity.Level);
    }

    [Fact]
    public void EnterWorld_ZoneSharesTheCharacterVitals()
    {
        EnterGame(1, "Ana", hp: 100, mp: 20);
        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((100, 120), (entity.CurrentHp, entity.MaxHp));

        Run(1000);

        Assert.True(_zone.TryGetEntity(1, out entity));
        Assert.Equal(102, entity.CurrentHp);
        Assert.True(_step.Online.TryGet(1, out var character));
        Assert.Equal(character.Vitals.CurrentHp, entity.CurrentHp);
    }

    [Fact]
    public void InvalidMoveIntent_IsCountedAndIgnored()
    {
        EnterGame(1, "Ana");
        _sessions.Sends.Clear();

        Send(1, new MoveIntent((Direction)200));
        Run();

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((3, 3), (entity.X, entity.Y));
        Assert.Empty(_sessions.Sends);
        Assert.Equal(1, _step.MessagesReceived);
    }

    [Fact]
    public void RejectedHandshake_DoesNotJoinZone()
    {
        Connect(1);
        Hello(1, "Ana", Protocol.Version + 1);

        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(0, _zone.Count);
        Assert.Empty(_sessions.Sends);
        Assert.Single(_sessions.SendAndDisconnects);
    }

    [Fact]
    public void MessageBeforeHello_DoesNotJoinZoneNorCount()
    {
        Connect(1);
        Send(1, new MoveIntent(Direction.North));

        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(0, _step.MessagesReceived);
        Assert.Single(_sessions.Disconnects);
    }

    [Fact]
    public void RepeatedEnterWorld_ClosesButLeavesZoneOnlyOnDisconnected()
    {
        EnterGame(1, "Ana");
        EnterGame(2, "Brann");
        _sessions.Sends.Clear();

        Send(1, new EnterWorldRequest("Ana"));
        Run();

        Assert.Single(_sessions.Disconnects);
        Assert.True(_zone.HasSession(1));

        // A intenção de uma sessão fechada não chega mais à zona.
        Send(1, new MoveIntent(Direction.East));
        Run();
        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((3, 3), (entity.X, entity.Y));

        Drop(1);
        Run();

        Assert.False(_zone.HasSession(1));
        Assert.Equal(new IServerMessage[] { new EntityDespawned(1) }, _sessions.SentTo(2));
        Assert.Single(_saver.Submitted);
    }

    [Fact]
    public void ConnectAndDisconnectWithoutHandshake_DoNotTouchZone()
    {
        Connect(1);
        Drop(1);

        Run();

        Assert.Equal(0, _zone.Count);
        Assert.Empty(_sessions.Sends);
    }

    [Fact]
    public void HandshakeTimeout_IsStillApplied()
    {
        Connect(1);
        Run();

        Run(5000);

        Assert.Single(_sessions.Disconnects);
        Assert.False(_zone.HasSession(1));
    }

    [Fact]
    public void Run_StepsZoneEvenWithoutCommands()
    {
        EnterGame(1, "Ana");
        Send(1, new MoveIntent(Direction.East));
        Run();
        _sessions.Sends.Clear();

        // Sem novos comandos: a intenção continua e a zona anda ao fim do passo.
        for (var i = 0; i < 5; i++)
        {
            Run();
        }

        Assert.True(_zone.TryGetEntity(1, out var entity));
        Assert.Equal((5, 3), (entity.X, entity.Y));
        Assert.Equal(new IServerMessage[] { new EntityMoved(1, 5, 3, 250) }, _sessions.SentTo(1));
    }
}

/// <summary>Recebe as cópias do ciclo e só as guarda, em ordem.</summary>
public sealed class RecordingSnapshotSink : ICharacterSnapshotSink
{
    /// <summary>Cópias recebidas, em ordem (as dos grupos também, na ordem do grupo).</summary>
    public List<CharacterSnapshot> Submitted { get; } = [];

    /// <summary>Grupos da gravação conjunta, em ordem.</summary>
    public List<IReadOnlyList<CharacterSnapshot>> SubmittedTogether { get; } = [];

    /// <inheritdoc />
    public void Submit(CharacterSnapshot snapshot) => Submitted.Add(snapshot);

    /// <inheritdoc />
    public void SubmitTogether(IReadOnlyList<CharacterSnapshot> snapshots)
    {
        SubmittedTogether.Add(snapshots.ToArray());
        Submitted.AddRange(snapshots);
    }
}
