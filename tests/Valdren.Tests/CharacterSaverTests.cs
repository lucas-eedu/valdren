using Valdren.Server;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.Persistence;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>Gravador fora do ciclo, com o repositório em memória.</summary>
public class CharacterSaverTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 15, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly FakeCharacterRepository _repository = new();
    private readonly StringWriter _log = new();
    private readonly CharacterSaver _saver;

    public CharacterSaverTests()
    {
        _saver = new CharacterSaver(_repository, TextWriter.Synchronized(_log));
    }

    private async Task<long> AddCharacter(string name)
    {
        var character = new Character
        {
            AccountId = 1,
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            ClassId = "dk",
            Level = 1,
            ZoneId = "vila-de-tharn",
            CreatedAt = Now,
            LastSeenAt = Now,
        };
        Assert.True(await _repository.TryAddAsync(character, CancellationToken.None));
        return character.Id;
    }

    private static CharacterSnapshot At(long id, int x, int minute = 0) =>
        new(id, "vila-de-tharn", x, 0, 1, 0, 120, 30, Now.AddMinutes(minute), [], []);

    [Fact]
    public async Task Submit_SavesSnapshot()
    {
        var id = await AddCharacter("Ana");

        _saver.Submit(At(id, 5));
        Assert.Equal(0, await _saver.FlushAsync(Wait));

        var saved = Assert.Single(_repository.Characters);
        Assert.Equal(5, saved.X);
        Assert.Equal((120, 30), (saved.CurrentHp, saved.CurrentMp));
        Assert.Equal(1, _saver.SavedCount);
        Assert.Equal(0, _saver.PendingCount);
    }

    [Fact]
    public async Task Submit_SavesTheLearnedSkills()
    {
        var id = await AddCharacter("Ana");

        _saver.Submit(At(id, 5) with { LearnedSkills = ["postura-de-muralha", "talho-firme"] });
        Assert.Equal(0, await _saver.FlushAsync(Wait));

        Assert.Equal(["postura-de-muralha", "talho-firme"], _repository.SkillsOf(id));
    }

    [Fact]
    public void Snapshot_EqualityIncludesTheLearnedSkills_WithNullAsEmpty()
    {
        var plain = At(1, 5);
        var withSkills = plain with { LearnedSkills = ["talho-firme"] };

        Assert.Equal(plain with { LearnedSkills = [] }, plain);
        Assert.Equal((plain with { LearnedSkills = [] }).GetHashCode(), plain.GetHashCode());
        Assert.NotEqual(plain, withSkills);
        Assert.Equal(withSkills, plain with { LearnedSkills = new[] { "talho-firme" } });
        Assert.Contains("LearnedSkills = [talho-firme]", withSkills.ToString());
    }

    [Fact]
    public async Task NewestWins_SnapshotWaitingIsReplacedAndOnlyFirstAndLastAreWritten()
    {
        var id = await AddCharacter("Ana");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = _ =>
        {
            started.TrySetResult();
            return release.Task;
        };

        _saver.Submit(At(id, 1, 1));
        await started.Task.WaitAsync(Wait);

        // A primeira está gravando: as próximas disputam o lugar de "próxima".
        _saver.Submit(At(id, 2, 2));
        _saver.Submit(At(id, 3, 3));
        _saver.Submit(At(id, 4, 4));
        release.SetResult();

        Assert.Equal(0, await _saver.FlushAsync(Wait));
        Assert.Equal([1, 4], _repository.Saved.Select(s => s.X));
        Assert.Equal(4, Assert.Single(_repository.Characters).X);
        Assert.Equal(2, _saver.DiscardedCount);
        Assert.Equal(1, _repository.MaxConcurrentSaves);
    }

    [Fact]
    public async Task SameCharacter_IsNeverSavedInParallel_OtherCharactersAre()
    {
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = 0;
        var bothStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = _ =>
        {
            if (Interlocked.Increment(ref waiting) == 2)
            {
                bothStarted.TrySetResult();
            }

            return release.Task;
        };

        _saver.Submit(At(ana, 1));
        _saver.Submit(At(brann, 1));
        _saver.Submit(At(ana, 2));
        await bothStarted.Task.WaitAsync(Wait);
        Assert.Equal(2, _saver.PendingCount);
        release.SetResult();

        Assert.Equal(0, await _saver.FlushAsync(Wait));
        Assert.Equal([1, 2], _repository.Saved.Where(s => s.CharacterId == ana).Select(s => s.X));
        Assert.Equal(2, _repository.MaxConcurrentSaves);
    }

    [Fact]
    public async Task WaitFor_CompletesOnlyAfterPendingSavesOfThatCharacter()
    {
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = s => s.CharacterId == ana ? release.Task : Task.CompletedTask;

        Assert.True(_saver.WaitForAsync(ana).IsCompleted);
        _saver.Submit(At(ana, 7));
        var waitAna = _saver.WaitForAsync(ana);
        await _saver.WaitForAsync(brann).WaitAsync(Wait);

        await Task.Delay(50);
        Assert.False(waitAna.IsCompleted);

        release.SetResult();
        await waitAna.WaitAsync(Wait);
        Assert.Equal(7, _repository.Characters.Single(c => c.Id == ana).X);
    }

    [Fact]
    public async Task FailedSave_IsLoggedAndNextSnapshotStillSaves()
    {
        var id = await AddCharacter("Ana");

        _saver.Submit(At(id + 100, 1));
        Assert.Equal(0, await _saver.FlushAsync(Wait));
        Assert.Equal(1, _saver.FailedCount);
        Assert.Contains("não encontrado", _log.ToString());

        _saver.Submit(At(id, 9));
        Assert.Equal(0, await _saver.FlushAsync(Wait));
        Assert.Equal(9, Assert.Single(_repository.Characters).X);
    }

    [Fact]
    public async Task Flush_ReturnsHowManyAreStillPendingAfterTimeout()
    {
        var id = await AddCharacter("Ana");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = _ => release.Task;

        _saver.Submit(At(id, 1));

        Assert.Equal(1, await _saver.FlushAsync(TimeSpan.FromMilliseconds(50)));
        release.SetResult();
        Assert.Equal(0, await _saver.FlushAsync(Wait));
    }

    [Fact]
    public async Task ShutdownSave_SnapshotsEveryCharacterInGameAndWaitsForTheWrites()
    {
        var clock = new FakeClock();
        var sessions = new RecordingSessionControl();
        var commands = new CommandQueue();
        var accounts = new FakeAccountAuthenticator(commands);
        var characters = new FakeCharacterRequests(commands);
        var gate = new HandshakeGate(clock, sessions, accounts, characters);
        var zone = new Zone("zona-de-teste", TestZone.Grid, TestZone.EntryX, TestZone.EntryY, clock, sessions);
        var step = new GameStep(
            commands, gate, new GameWorld([zone], "zona-de-teste", TextWriter.Null), _saver, clock,
            TestGameData.Real, sessions);

        foreach (var (session, name) in new[] { (1L, "Ana"), (2L, "Brann") })
        {
            // O mesmo id no repositório e nos pedidos falsos.
            var id = await AddCharacter(name);
            Assert.Equal(id, characters.Seed(accounts.IdOf(name), name));
            commands.TryWrite(IncomingCommand.Connected(session));
            commands.TryWrite(IncomingCommand.Received(session, new ClientHello(Protocol.Version)));
            commands.TryWrite(IncomingCommand.Received(
                session, new LoginRequest(name, FakeAccountAuthenticator.GoodPassword)));
        }

        clock.Advance(TimeSpan.FromMilliseconds(50));
        step.Run();
        commands.TryWrite(IncomingCommand.Received(1, new EnterWorldRequest("Ana")));
        commands.TryWrite(IncomingCommand.Received(2, new EnterWorldRequest("Brann")));
        clock.Advance(TimeSpan.FromMilliseconds(50));
        step.Run();
        commands.TryWrite(IncomingCommand.Received(2, new MoveIntent(Direction.South)));
        clock.Advance(TimeSpan.FromMilliseconds(50));
        step.Run();
        Assert.Equal(2, step.Online.Count);

        var result = await ShutdownSave.RunAsync(step, _saver, Wait);

        Assert.Equal(new ShutdownSaveResult(2, 0, Wait), result);
        Assert.Equal("Personagens salvos na parada: 2.", result.Describe());
        Assert.Equal(
            new[] { ("Ana", 3, 3), ("Brann", 3, 4) },
            _repository.Characters.OrderBy(c => c.Id).Select(c => (c.Name, c.X, c.Y)).ToArray());
    }

    [Fact]
    public void ShutdownSaveDescribe_ReportsUnsaved()
    {
        var text = new ShutdownSaveResult(5, 2, TimeSpan.FromSeconds(10)).Describe();

        Assert.Equal("Personagens salvos na parada: 3 de 5; 2 ficaram sem salvar no prazo de 10 s.", text);
    }

    [Fact]
    public void ShutdownTimeout_IsTenSeconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), ShutdownSave.DefaultTimeout);
    }
}
