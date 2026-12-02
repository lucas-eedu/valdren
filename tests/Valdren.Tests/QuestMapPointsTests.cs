using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Escolha dos pontos <c>local</c> do minimapa (<see cref="QuestMapPoints"/>):
/// só os do tipo <c>local</c> da zona cujo id está entre os ativos.
/// </summary>
public class QuestMapPointsTests
{
    private static readonly ZonePoint[] Points =
    [
        new(1, 1, ZonePointType.Entry, null),
        new(2, 2, ZonePointType.Npc, "marco-de-teste"),
        new(3, 3, ZonePointType.Local, "marco-de-teste", Radius: 2),
        new(4, 4, ZonePointType.Local, "outro-marco"),
        new(5, 5, ZonePointType.Local, "terceiro-marco"),
    ];

    [Fact]
    public void ReturnsOnlyTheLocalsWithActiveIds_InTheZoneOrder()
    {
        var shown = QuestMapPoints.LocalsToShow(Points, ["terceiro-marco", "marco-de-teste"]);

        Assert.Equal([Points[2], Points[4]], shown);
    }

    [Fact]
    public void NoActiveIds_OrNoPoints_ReturnsNothing()
    {
        Assert.Empty(QuestMapPoints.LocalsToShow(Points, []));
        Assert.Empty(QuestMapPoints.LocalsToShow(Points, null));
        Assert.Empty(QuestMapPoints.LocalsToShow(null, ["marco-de-teste"]));
    }

    [Fact]
    public void IdFromAnotherZone_IsNotShown()
    {
        Assert.Empty(QuestMapPoints.LocalsToShow(Points, ["marco-de-outra-zona"]));
    }

    [Fact]
    public void WorksWithTheStateOfTheClient()
    {
        var state = new ClientQuestState();
        state.Apply(new Valdren.Shared.Messages.QuestAccepted("teste-ir-ate", [0]));

        var shown = QuestMapPoints.LocalsToShow(Points, state.ActiveGoToLocalIds(TestQuests.Data));

        Assert.Equal([Points[2]], shown);
    }
}
