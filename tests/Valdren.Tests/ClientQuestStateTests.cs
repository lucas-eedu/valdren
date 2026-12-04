using Valdren.Shared.Messages;
using Valdren.Shared.Quests;

namespace Valdren.Tests;

/// <summary>
/// Estado das missões e dos marcadores no cliente (<see cref="ClientQuestState"/>):
/// aplica as mensagens do servidor, ignora o que não conhece sem lançar
/// exceção e guarda o marcador por entidade só como recebido.
/// </summary>
public class ClientQuestStateTests
{
    private static ActiveQuests Active(params (string Id, int[] Progress)[] quests) =>
        new(quests.Select(q => new QuestProgressState(q.Id, q.Progress)).ToArray());

    [Fact]
    public void StartsEmpty()
    {
        var state = new ClientQuestState();

        Assert.Equal(0, state.Count);
        Assert.Empty(state.Active);
        Assert.Empty(state.Markers);
        Assert.Equal(QuestMarker.None, state.MarkerFor(7));
    }

    [Fact]
    public void ActiveQuests_ReplacesEverything_InTheReceivedOrder()
    {
        var state = new ClientQuestState();
        state.Apply(new QuestAccepted("antiga", [0]));

        state.Apply(Active(("teste-falar", [0]), ("teste-derrotar", [1])));

        Assert.Equal(["teste-falar", "teste-derrotar"], state.Active.Select(q => q.QuestId));
        Assert.False(state.IsActive("antiga"));
        Assert.True(state.TryGetProgress("teste-derrotar", out var progress));
        Assert.Equal([1], progress);
    }

    [Fact]
    public void Current_WithoutActiveQuests_IsNull()
    {
        Assert.Null(new ClientQuestState().Current);
    }

    [Fact]
    public void Current_IsTheFirstActive_InTheReceivedOrder()
    {
        var state = new ClientQuestState();
        state.Apply(Active(("teste-falar", [0]), ("teste-derrotar", [1])));
        state.Apply(new QuestAccepted("c", [0]));

        Assert.Equal("teste-falar", state.Current?.QuestId);
        Assert.Equal([0], state.Current!.Progress);
    }

    [Fact]
    public void Current_FollowsProgress_AndMovesOnWhenTheFirstLeaves()
    {
        var state = new ClientQuestState();
        state.Apply(Active(("a", [0]), ("b", [2])));

        state.Apply(new QuestProgress("a", 0, 1));
        Assert.Equal([1], state.Current!.Progress);

        state.Apply(new QuestCompleted("a"));
        Assert.Equal("b", state.Current?.QuestId);
        Assert.Equal([2], state.Current!.Progress);

        state.Apply(new QuestAbandoned("b"));
        Assert.Null(state.Current);
    }

    [Fact]
    public void QuestAccepted_AddsAtTheEnd_OrReplacesTheProgressInPlace()
    {
        var state = new ClientQuestState();
        state.Apply(Active(("a", [0]), ("b", [0])));

        state.Apply(new QuestAccepted("c", [0, 0]));
        state.Apply(new QuestAccepted("a", [3]));

        Assert.Equal(["a", "b", "c"], state.Active.Select(q => q.QuestId));
        Assert.True(state.TryGetProgress("a", out var progress));
        Assert.Equal([3], progress);
    }

    [Fact]
    public void QuestProgress_ChangesTheObjective()
    {
        var state = new ClientQuestState();
        state.Apply(new QuestAccepted("teste-derrotar", [0]));

        Assert.True(state.Apply(new QuestProgress("teste-derrotar", 0, 1)));

        Assert.True(state.TryGetProgress("teste-derrotar", out var progress));
        Assert.Equal([1], progress);
    }

    [Fact]
    public void QuestProgress_UnknownQuestOrIndex_IsIgnored()
    {
        var state = new ClientQuestState();
        state.Apply(new QuestAccepted("teste-derrotar", [0]));

        Assert.False(state.Apply(new QuestProgress("sumida", 0, 1)));
        Assert.False(state.Apply(new QuestProgress("teste-derrotar", 1, 1)));
        Assert.False(state.Apply(new QuestProgress("teste-derrotar", -1, 1)));
        Assert.False(state.Apply(new QuestProgress(null!, 0, 1)));

        Assert.True(state.TryGetProgress("teste-derrotar", out var progress));
        Assert.Equal([0], progress);
        Assert.False(state.IsActive("sumida"));
    }

    [Fact]
    public void CompletedAndAbandoned_RemoveTheQuest()
    {
        var state = new ClientQuestState();
        state.Apply(Active(("a", [0]), ("b", [0]), ("c", [0])));

        Assert.True(state.Apply(new QuestCompleted("b")));
        Assert.True(state.Apply(new QuestAbandoned("a")));
        Assert.False(state.Apply(new QuestAbandoned("sumida")));
        Assert.False(state.Apply(new QuestCompleted("b")));

        Assert.Equal(["c"], state.Active.Select(q => q.QuestId));
    }

    [Fact]
    public void Markers_KeepTheLastReceived_AndNoneRemoves()
    {
        var state = new ClientQuestState();

        state.Apply(new NpcQuestMarker(10, QuestMarker.Available));
        state.Apply(new NpcQuestMarker(11, QuestMarker.Available));
        state.Apply(new NpcQuestMarker(10, QuestMarker.Deliverable));
        Assert.Equal(QuestMarker.Deliverable, state.MarkerFor(10));
        Assert.Equal(QuestMarker.Available, state.MarkerFor(11));

        state.Apply(new NpcQuestMarker(11, QuestMarker.None));
        Assert.Equal(QuestMarker.None, state.MarkerFor(11));
        Assert.Equal([10], state.Markers.Keys);
    }

    [Fact]
    public void ForgetEntity_ClearMarkers_AndClear()
    {
        var state = new ClientQuestState();
        state.Apply(new QuestAccepted("a", [0]));
        state.Apply(new NpcQuestMarker(10, QuestMarker.Available));
        state.Apply(new NpcQuestMarker(11, QuestMarker.Deliverable));

        state.ForgetEntity(10);
        Assert.Equal(QuestMarker.None, state.MarkerFor(10));
        Assert.Equal(QuestMarker.Deliverable, state.MarkerFor(11));

        state.ClearMarkers();
        Assert.Empty(state.Markers);
        Assert.True(state.IsActive("a"));

        state.Apply(new NpcQuestMarker(12, QuestMarker.Available));
        state.Clear();
        Assert.Empty(state.Markers);
        Assert.Equal(0, state.Count);
    }

    [Fact]
    public void ActiveGoToLocalIds_OnlyIncompleteGoToObjectives_WithoutRepetition()
    {
        var state = new ClientQuestState();
        state.Apply(Active(("teste-ir-ate", [0]), ("teste-derrotar", [0]), ("sumida", [0])));

        Assert.Equal(["marco-de-teste"], state.ActiveGoToLocalIds(TestQuests.Data));
        Assert.Empty(state.ActiveGoToLocalIds(null));

        state.Apply(new QuestProgress("teste-ir-ate", 0, 1));
        Assert.Empty(state.ActiveGoToLocalIds(TestQuests.Data));

        state.Apply(new QuestAbandoned("teste-ir-ate"));
        state.Apply(new QuestAccepted("teste-ir-ate", [0]));
        Assert.Equal(["marco-de-teste"], state.ActiveGoToLocalIds(TestQuests.Data));
    }

    [Fact]
    public void CompletesObjective_OnlyWhenTheValueReachesTheCount()
    {
        var state = new ClientQuestState();
        state.Apply(new QuestAccepted("teste-derrotar", [0]));
        var data = TestQuests.Data;

        Assert.False(state.CompletesObjective(new QuestProgress("teste-derrotar", 0, 1), data));
        Assert.True(state.CompletesObjective(new QuestProgress("teste-derrotar", 0, 2), data));
        Assert.False(state.CompletesObjective(new QuestProgress("teste-derrotar", 1, 2), data));
        Assert.False(state.CompletesObjective(new QuestProgress("sumida", 0, 2), data));
        Assert.False(state.CompletesObjective(new QuestProgress("teste-derrotar", 0, 2), null));

        state.Apply(new QuestProgress("teste-derrotar", 0, 2));
        Assert.False(state.CompletesObjective(new QuestProgress("teste-derrotar", 0, 2), data));
    }

    [Fact]
    public void AllObjectivesDone_ComparesWithTheCount()
    {
        var quest = TestQuests.Get("teste-derrotar");

        Assert.False(ClientQuestState.AllObjectivesDone(quest, [1]));
        Assert.False(ClientQuestState.AllObjectivesDone(quest, []));
        Assert.True(ClientQuestState.AllObjectivesDone(quest, [2]));
        Assert.True(ClientQuestState.AllObjectivesDone(quest, [5]));
    }
}
