using System.Collections.Concurrent;
using Valdren.Server.Characters;
using Valdren.Server.Persistence;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using static Valdren.Tests.TradeTestWorld;

namespace Valdren.Tests;

/// <summary>
/// Concorrência da troca (#236): pela memória e pela ordem dos comandos no
/// passo (revisão velha, duas trocas, dois pedidos, item que sai do
/// inventário depois da confirmação, troca e desconexão ou troca de zona no
/// mesmo passo) e pelo <see cref="CharacterSaver"/> com várias threads
/// (ordem por personagem, nunca duas gravações do mesmo personagem ao mesmo
/// tempo, o grupo numa chamada só, substituição, espera e novas tentativas).
/// </summary>
public class TradeConcurrencyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 15, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    // Pela memória e pela ordem dos comandos

    [Fact]
    public void ConfirmWithOldRevision_InTheSameStepAsAnOfferChange_IsStale_AndNothingChanges()
    {
        var w = new TradeTestWorld();
        w.OpenTrade();
        w.OfferBothAndConfirmAna();
        var before = w.Totals(1, 2);

        // Ana muda a oferta e, no mesmo passo, Brann confirma o que tinha visto (revisão 3).
        w.Send(1, new TradeSetOffer([new TradeOfferItem(Tonic, 2)]));
        w.Send(2, new TradeConfirm(3));
        w.Run();

        Assert.Equal([new TradeRejected(TradeRejectReason.StaleRevision)], w.Sent<TradeRejected>(2));
        Assert.True(w.Step.Trades.IsTrading(1));
        Assert.Equal(4, w.Step.Trades.RevisionOf(1));
        var state = w.Sent<TradeState>(2).Last();
        Assert.False(state.MyConfirmed);
        Assert.False(state.PartnerConfirmed);
        Assert.Equal(before, w.Totals(1, 2));
        Assert.Equal([new InventoryEntry(0, Tonic, 5)], w.InventoryOf(1));
        Assert.Empty(w.Saver.SubmittedTogether);
    }

    [Fact]
    public void APlayerInTwoTrades_IsRefused()
    {
        var w = new TradeTestWorld();
        w.OpenTrade();
        w.EnterGame(3, "Carla", 4);
        w.Sessions.Sends.Clear();

        w.Send(3, new TradeRequest(0, "Ana"));
        w.Send(1, new TradeRequest(0, "Carla"));
        w.Run();

        Assert.Equal([new TradeRejected(TradeRejectReason.TargetBusy)], w.Sent<TradeRejected>(3));
        Assert.Equal([new TradeRejected(TradeRejectReason.AlreadyTrading)], w.Sent<TradeRejected>(1));
        Assert.Equal(1, w.Step.Trades.OpenTradeCount);
        Assert.Equal(0, w.Step.Trades.PendingRequestCount);
    }

    [Fact]
    public void TwoRequestsForTheSameTarget_InTheSameStep_TheSecondIsTargetHasRequest()
    {
        var w = new TradeTestWorld();
        w.EnterGame(1, "Ana", 2);
        w.EnterGame(2, "Brann", 3);
        w.EnterGame(3, "Carla", 4);
        w.Sessions.Sends.Clear();

        w.Send(1, new TradeRequest(0, "Brann"));
        w.Send(3, new TradeRequest(0, "Brann"));
        w.Run();

        Assert.Single(w.Sent<TradeRequestReceived>(2));
        Assert.Empty(w.Sent<TradeRejected>(1));
        Assert.Equal([new TradeRejected(TradeRejectReason.TargetHasRequest)], w.Sent<TradeRejected>(3));
    }

    [Fact]
    public void OfferedItemEquippedAfterTheConfirmation_IsOfferUnavailable_AndNothingChanges()
    {
        var w = new TradeTestWorld();
        w.OpenTrade();
        w.OfferBothAndConfirmAna();
        var before = w.Totals(1, 2);

        // Brann veste a espada oferecida e então confirma.
        w.Send(2, new EquipItem(0, EquipmentSlot.MainHand));
        w.Send(2, new TradeConfirm(3));
        w.Run();

        Assert.Equal([new TradeClosed("Brann", TradeCloseReason.OfferUnavailable)], w.Sent<TradeClosed>(1));
        Assert.Equal([new TradeClosed("Ana", TradeCloseReason.OfferUnavailable)], w.Sent<TradeClosed>(2));
        Assert.Equal(before, w.Totals(1, 2));
        Assert.Equal([new InventoryEntry(0, Tonic, 5)], w.InventoryOf(1));
        Assert.Empty(w.InventoryOf(2));
        Assert.Empty(w.Saver.SubmittedTogether);
        Assert.Equal(string.Empty, w.Log.ToString());
    }

    [Fact]
    public void OfferedConsumableUsedAfterTheConfirmation_IsOfferUnavailable_AndNothingChanges()
    {
        var w = new TradeTestWorld();
        w.OpenTrade(anaHp: 10);
        w.OfferBothAndConfirmAna(ana: [new TradeOfferItem(Tonic, 5)]);

        // Ana usa um dos tônicos oferecidos (pela barra ou pelo uso automático) e Brann confirma.
        w.Send(1, new UseItem(Tonic));
        w.Run();
        var afterUse = w.Totals(1, 2);
        w.Send(2, new TradeConfirm(3));
        w.Run();

        Assert.Equal([new TradeClosed("Ana", TradeCloseReason.OfferUnavailable)], w.Sent<TradeClosed>(2));
        Assert.Equal(afterUse, w.Totals(1, 2));
        Assert.Equal(4, afterUse[Tonic]);
        Assert.Equal([new InventoryEntry(0, Tonic, 4)], w.InventoryOf(1));
        Assert.Equal([new InventoryEntry(0, Sword, 1)], w.InventoryOf(2));
        Assert.Empty(w.Saver.SubmittedTogether);
    }

    [Fact]
    public void OfferedItemMovedInsideTheInventory_StillTrades_WithoutDuplicatingOrLosing()
    {
        // Mover dentro do inventário não tira o item dele: a troca segue e a soma se mantém.
        var w = new TradeTestWorld();
        w.OpenTrade();
        w.OfferBothAndConfirmAna();
        var before = w.Totals(1, 2);

        w.Send(1, new MoveInventoryItem(0, 7));
        w.Send(2, new TradeConfirm(3));
        w.Run();

        Assert.Equal([new TradeClosed("Ana", TradeCloseReason.Completed)], w.Sent<TradeClosed>(2));
        Assert.Equal(before, w.Totals(1, 2));
        Assert.Equal(2, w.Step.Online.TryGet(1, out var ana) ? ana.Inventory.CountOf(Tonic) : -1);
        Assert.Equal(3, w.Step.Online.TryGet(2, out var brann) ? brann.Inventory.CountOf(Tonic) : -1);
    }

    [Fact]
    public void CompletedTradeAndDisconnect_InTheSameStep_JointSaveGoesFirst()
    {
        var w = new TradeTestWorld();
        w.OpenTrade();
        w.OfferBothAndConfirmAna();

        w.Send(2, new TradeConfirm(3));
        w.Disconnect(1);
        w.Run();

        var group = Assert.Single(w.Saver.SubmittedTogether);
        Assert.Equal(3, w.Saver.Submitted.Count);
        Assert.Equal(group, w.Saver.Submitted.Take(2));
        Assert.Equal(1, w.Saver.Submitted[2].CharacterId);
        Assert.Equal([new InventoryEntry(0, Tonic, 2), new InventoryEntry(1, Sword, 1)], w.Saver.Submitted[2].Inventory);
    }

    [Fact]
    public void CompletedTradeAndZoneChange_InTheSameStep_JointSaveGoesFirst()
    {
        var w = new TradeTestWorld();
        w.OpenTrade(anaX: 14, brannX: 17);
        w.OfferBothAndConfirmAna();

        // Brann anda até ocupar o tile da saída; o fim do passo dele é a troca de zona.
        w.Send(2, new MoveIntent(Direction.East));
        for (var i = 0; i < 40; i++)
        {
            w.Run();
            Assert.True(w.A.TryGetEntity(2, out var brann));
            if (brann.X == 19)
            {
                break;
            }
        }

        Assert.True(w.Step.Trades.IsTrading(2));
        w.Send(2, new TradeConfirm(3));
        w.Run(300);

        Assert.True(w.B.HasSession(2));
        var group = Assert.Single(w.Saver.SubmittedTogether);
        Assert.Equal(group, w.Saver.Submitted.Take(2));
        var transfer = w.Saver.Submitted.Skip(2).Single();
        Assert.Equal((2L, "b"), (transfer.CharacterId, transfer.ZoneId));
        Assert.Equal([new InventoryEntry(0, Tonic, 3)], transfer.Inventory);
        Assert.Equal([new TradeClosed("Ana", TradeCloseReason.Completed)], w.Sent<TradeClosed>(2));
    }

    // Pelo CharacterSaver

    private readonly FakeCharacterRepository _repository = new();
    private readonly StringWriter _log = new();

    private CharacterSaver NewSaver() =>
        new(_repository, TextWriter.Synchronized(_log), groupRetryDelay: TimeSpan.Zero);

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

    private static CharacterSnapshot At(long id, int x) =>
        new(id, "vila-de-tharn", x, 0, 1, 0, 120, 30, Now.AddSeconds(x), [], []);

    /// <summary>Marcas (X) das cópias gravadas do personagem, em ordem; ler só depois do Flush.</summary>
    private List<int> SavedXOf(long id) =>
        _repository.Saved.Where(s => s.CharacterId == id).Select(s => s.X).ToList();

    [Fact]
    public async Task ManyThreads_KeepTheOrderPerCharacter_AndNeverSaveTheSameCharacterTwiceAtOnce()
    {
        var saver = NewSaver();
        var ids = new[] { await AddCharacter("Ana"), await AddCharacter("Brann"), await AddCharacter("Carla"), await AddCharacter("Duda") };
        var running = new ConcurrentDictionary<long, int>();
        var overlaps = 0;
        _repository.BeforeSave = async s =>
        {
            if (running.AddOrUpdate(s.CharacterId, 1, (_, v) => v + 1) > 1)
            {
                Interlocked.Increment(ref overlaps);
            }

            await Task.Delay(1);
            running.AddOrUpdate(s.CharacterId, 0, (_, v) => v - 1);
        };

        // A ordem de chegada de cada personagem fica registrada sob a mesma trava da entrega.
        var arrival = ids.ToDictionary(id => id, _ => new List<int>());
        var gate = new object();
        var seq = 0;
        (long, long)[] pairs = [(ids[0], ids[1]), (ids[2], ids[3]), (ids[0], ids[2]), (ids[1], ids[3])];
        Parallel.For(0, 300, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            lock (gate)
            {
                var x = ++seq;
                if (i % 3 == 0)
                {
                    var (a, b) = pairs[i % pairs.Length];
                    saver.SubmitTogether([At(a, x), At(b, x)]);
                    arrival[a].Add(x);
                    arrival[b].Add(x);
                }
                else
                {
                    var id = ids[i % ids.Length];
                    saver.Submit(At(id, x));
                    arrival[id].Add(x);
                }
            }
        });

        Assert.Equal(0, await saver.FlushAsync(Wait));
        Assert.Equal(0, overlaps);
        foreach (var id in ids)
        {
            var saved = SavedXOf(id);
            Assert.NotEmpty(saved);

            // Sempre crescente (na ordem de chegada) e a última entregue é a gravada por último.
            Assert.Equal(saved.Order(), saved);
            Assert.Equal(saved.Count, saved.Distinct().Count());
            Assert.All(saved, x => Assert.Contains(x, arrival[id]));
            Assert.Equal(arrival[id].Last(), saved.Last());
            Assert.Equal(arrival[id].Last(), _repository.Characters.Single(c => c.Id == id).X);
        }

        // Cada grupo gravado tem os dois personagens (uma parte pode ter sido trocada por uma cópia mais nova).
        Assert.All(_repository.SavedTogether, group => Assert.Equal(2, group.Select(s => s.CharacterId).Distinct().Count()));
        Assert.NotEmpty(_repository.SavedTogether);
    }

    [Fact]
    public async Task Group_IsOneRepositoryCall()
    {
        var saver = NewSaver();
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");

        saver.SubmitTogether([At(brann, 2), At(ana, 1)]);
        Assert.Equal(0, await saver.FlushAsync(Wait));

        Assert.Equal(1, _repository.SaveTogetherCalls);
        var group = Assert.Single(_repository.SavedTogether);
        Assert.Equal(new[] { ana, brann }, group.Select(s => s.CharacterId));
        Assert.Equal((1, 2), (_repository.Characters.Single(c => c.Id == ana).X, _repository.Characters.Single(c => c.Id == brann).X));
        Assert.Equal(2, saver.SavedCount);
    }

    [Fact]
    public async Task Group_DiscardsTheWaitingSingleCopy()
    {
        var saver = NewSaver();
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = s =>
        {
            if (s.X == 1)
            {
                started.TrySetResult();
                return release.Task;
            }

            return Task.CompletedTask;
        };

        saver.Submit(At(ana, 1));
        await started.Task.WaitAsync(Wait);
        saver.Submit(At(ana, 2));
        saver.SubmitTogether([At(ana, 3), At(brann, 3)]);
        release.SetResult();

        Assert.Equal(0, await saver.FlushAsync(Wait));
        Assert.Equal([1, 3], SavedXOf(ana));
        Assert.Equal([3], SavedXOf(brann));
        Assert.Equal(1, saver.DiscardedCount);
    }

    [Fact]
    public async Task SingleCopyBeforeTheGroupStarts_ReplacesItsPartInTheGroup()
    {
        var saver = NewSaver();
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = s =>
        {
            if (s.X == 1)
            {
                started.TrySetResult();
                return release.Task;
            }

            return Task.CompletedTask;
        };

        // Ana grava a cópia 1: o grupo espera. A cópia 5 chega antes de o grupo começar.
        saver.Submit(At(ana, 1));
        await started.Task.WaitAsync(Wait);
        saver.SubmitTogether([At(ana, 2), At(brann, 2)]);
        saver.Submit(At(ana, 5));
        release.SetResult();

        Assert.Equal(0, await saver.FlushAsync(Wait));
        var group = Assert.Single(_repository.SavedTogether);
        Assert.Equal(new[] { 5, 2 }, group.Select(s => s.X));
        Assert.Equal([1, 5], SavedXOf(ana));
        Assert.Equal(1, _repository.SaveTogetherCalls);
    }

    [Fact]
    public async Task SingleCopyAfterTheGroupStarts_IsSavedAfterIt()
    {
        var saver = NewSaver();
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = s =>
        {
            if (s.X == 2)
            {
                started.TrySetResult();
                return release.Task;
            }

            return Task.CompletedTask;
        };

        saver.SubmitTogether([At(ana, 2), At(brann, 2)]);
        await started.Task.WaitAsync(Wait);
        saver.Submit(At(ana, 7));
        saver.Submit(At(brann, 8));
        await Task.Delay(30);
        Assert.Equal(1, _repository.MaxConcurrentSaves);
        release.SetResult();

        Assert.Equal(0, await saver.FlushAsync(Wait));
        Assert.Equal([2, 7], SavedXOf(ana));
        Assert.Equal([2, 8], SavedXOf(brann));
        Assert.Equal(7, _repository.Characters.Single(c => c.Id == ana).X);
    }

    [Fact]
    public async Task WaitForEitherMember_AndFlush_WaitForTheGroup()
    {
        var saver = NewSaver();
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = _ => release.Task;

        saver.SubmitTogether([At(ana, 1), At(brann, 1)]);
        var waitAna = saver.WaitForAsync(ana);
        var waitBrann = saver.WaitForAsync(brann);
        Assert.Equal(2, await saver.FlushAsync(TimeSpan.FromMilliseconds(50)));
        Assert.False(waitAna.IsCompleted);
        Assert.False(waitBrann.IsCompleted);

        release.SetResult();
        await waitAna.WaitAsync(Wait);
        await waitBrann.WaitAsync(Wait);
        Assert.Equal(0, await saver.FlushAsync(Wait));
        Assert.Equal(0, saver.PendingCount);
    }

    [Fact]
    public async Task FailingGroup_IsRetried_ThenLogged_AndTheQueueGoesOn()
    {
        var saver = NewSaver();
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");
        _repository.FailWith = new InvalidOperationException("banco fora");

        saver.SubmitTogether([At(ana, 1), At(brann, 1)]);
        Assert.Equal(0, await saver.FlushAsync(Wait));

        Assert.Equal(CharacterSaver.GroupAttempts, _repository.SaveTogetherCalls);
        Assert.Equal(3, CharacterSaver.GroupAttempts);
        Assert.Contains($"Troca não gravada: personagens {ana} e {brann}: InvalidOperationException.", _log.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, saver.FailedCount);
        Assert.Empty(_repository.SavedTogether);

        // A fila segue: a próxima gravação do personagem sai normal.
        _repository.FailWith = null;
        saver.Submit(At(ana, 4));
        Assert.Equal(0, await saver.FlushAsync(Wait));
        Assert.Equal(4, _repository.Characters.Single(c => c.Id == ana).X);
    }

    [Fact]
    public async Task FailingGroup_SucceedsOnALaterAttempt_StayingInFrontOfTheQueue()
    {
        var saver = NewSaver();
        var ana = await AddCharacter("Ana");
        var brann = await AddCharacter("Brann");
        _repository.FailWith = new InvalidOperationException("banco fora");
        var calls = 0;
        var secondAttempt = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _repository.BeforeSave = async s =>
        {
            // Uma chamada por cópia: a 3ª é o começo da segunda tentativa.
            if (s.X == 1 && Interlocked.Increment(ref calls) == 3)
            {
                secondAttempt.TrySetResult();
                await release.Task;
                _repository.FailWith = null;
            }
        };

        saver.SubmitTogether([At(ana, 1), At(brann, 1)]);
        await secondAttempt.Task.WaitAsync(Wait);

        // Chega no meio das tentativas: grava depois do grupo.
        saver.Submit(At(ana, 6));
        release.SetResult();

        Assert.Equal(0, await saver.FlushAsync(Wait));
        Assert.Equal(2, _repository.SaveTogetherCalls);
        Assert.Equal([1, 6], SavedXOf(ana));
        Assert.Equal(6, _repository.Characters.Single(c => c.Id == ana).X);
        Assert.Equal(0, saver.FailedCount);
        Assert.DoesNotContain("Troca não gravada", _log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupWithAMissingCharacter_IsLogged_AndNothingIsSaved()
    {
        var saver = NewSaver();
        var ana = await AddCharacter("Ana");

        saver.SubmitTogether([At(ana, 1), At(ana + 100, 1)]);
        Assert.Equal(0, await saver.FlushAsync(Wait));

        Assert.Equal(1, _repository.SaveTogetherCalls);
        Assert.Empty(_repository.SavedTogether);
        Assert.Equal(0, _repository.Characters.Single(c => c.Id == ana).X);
        Assert.Contains("Troca não gravada", _log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SubmitTogether_NeedsTwoDifferentCharacters()
    {
        var saver = NewSaver();

        Assert.Throws<ArgumentException>(() => saver.SubmitTogether([At(1, 1)]));
        Assert.Throws<ArgumentException>(() => saver.SubmitTogether([At(1, 1), At(1, 2)]));
        Assert.Equal(0, saver.PendingCount);
    }
}
