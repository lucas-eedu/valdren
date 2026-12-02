using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Escolhas visíveis de um nó de diálogo (<see cref="DialogRules.VisibleChoices"/>),
/// a regra pura que o servidor e o cliente usam: <c>minLevel</c> até o nível
/// e <c>classId</c> igual à classe, na ordem do arquivo, com o índice original.
/// </summary>
public class DialogRulesTests
{
    private static readonly DialogNodeData Node = new(
        "no",
        "Fala.",
        [
            new DialogChoiceData("Livre", NextNodeId: "no"),
            new DialogChoiceData("Nível 5", NextNodeId: "no", MinLevel: 5),
            new DialogChoiceData("Mago", ActionId: DialogActionIds.Close, ClassId: "mago"),
            new DialogChoiceData("Mago nível 10", ActionId: DialogActionIds.Close, MinLevel: 10, ClassId: "mago"),
            new DialogChoiceData("Sair", ActionId: DialogActionIds.Close),
        ]);

    private static (int Index, string Text)[] Visible(int level, string? classId) =>
        DialogRules.VisibleChoices(Node, level, classId).Select(v => (v.OriginalIndex, v.Choice.Text)).ToArray();

    [Fact]
    public void WithoutMeetingConditions_OnlyUnconditionalChoicesAppear()
    {
        Assert.Equal([(0, "Livre"), (4, "Sair")], Visible(1, "dk"));
    }

    [Fact]
    public void MinLevel_AppearsFromThatLevelOn()
    {
        Assert.Equal([(0, "Livre"), (4, "Sair")], Visible(4, "dk"));
        Assert.Equal([(0, "Livre"), (1, "Nível 5"), (4, "Sair")], Visible(5, "dk"));
        Assert.Equal([(0, "Livre"), (1, "Nível 5"), (4, "Sair")], Visible(30, "dk"));
    }

    [Fact]
    public void ClassId_AppearsOnlyForThatClass_WithExactComparison()
    {
        Assert.Equal([(0, "Livre"), (2, "Mago"), (4, "Sair")], Visible(1, "mago"));
        Assert.Equal([(0, "Livre"), (4, "Sair")], Visible(1, "Mago"));
        Assert.Equal([(0, "Livre"), (4, "Sair")], Visible(1, null));
    }

    [Fact]
    public void BothConditions_NeedBoth()
    {
        Assert.Equal([(0, "Livre"), (1, "Nível 5"), (4, "Sair")], Visible(10, "dk"));
        Assert.Equal([(0, "Livre"), (1, "Nível 5"), (2, "Mago"), (4, "Sair")], Visible(9, "mago"));
        Assert.Equal(
            [(0, "Livre"), (1, "Nível 5"), (2, "Mago"), (3, "Mago nível 10"), (4, "Sair")],
            Visible(10, "mago"));
    }

    [Fact]
    public void HasCondition_IsTrueWithMinLevelOrClassId()
    {
        Assert.Equal([false, true, true, true, false], Node.Choices.Select(c => c.HasCondition));
    }

    private static readonly QuestData Quest = new(
        "entrega",
        "Entrega",
        QuestCategory.Side,
        "Oferta.",
        "Andamento.",
        "Conclusão.",
        "ferreira",
        "ferreira",
        3,
        [],
        [new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: "ferreira")]);

    private static readonly GameData QuestGameData = new([], [], quests: [Quest]);

    private static readonly DialogNodeData QuestNode = new(
        "no",
        "Fala.",
        [
            new DialogChoiceData("Aceitar", ActionId: DialogActionIds.AcceptQuest, QuestId: "entrega"),
            new DialogChoiceData("Entregar", ActionId: DialogActionIds.DeliverQuest, QuestId: "entrega"),
            new DialogChoiceData("Aceitar mago", ActionId: DialogActionIds.AcceptQuest, ClassId: "mago", QuestId: "entrega"),
            new DialogChoiceData("Sair", ActionId: DialogActionIds.Close),
        ]);

    private static string[] QuestVisible(int level, string? classId, QuestChoiceContext? context) =>
        DialogRules.VisibleChoices(QuestNode, level, classId, context).Select(v => v.Choice.Text).ToArray();

    [Fact]
    public void QuestChoice_WithoutContext_NeverAppears()
    {
        Assert.Equal(["Sair"], QuestVisible(10, "mago", null));
    }

    [Fact]
    public void QuestChoice_HasCondition()
    {
        Assert.Equal([true, true, true, false], QuestNode.Choices.Select(c => c.HasCondition));
    }

    [Fact]
    public void QuestChoice_Accept_AppearsForTheGiverWithLevel_AndClassStillCounts()
    {
        var log = new Valdren.Shared.Quests.QuestLog();

        Assert.Equal(["Sair"], QuestVisible(2, "dk", new QuestChoiceContext(QuestGameData, log, "ferreira")));
        Assert.Equal(["Aceitar", "Sair"], QuestVisible(3, "dk", new QuestChoiceContext(QuestGameData, log, "ferreira")));
        Assert.Equal(
            ["Aceitar", "Aceitar mago", "Sair"],
            QuestVisible(3, "mago", new QuestChoiceContext(QuestGameData, log, "ferreira")));
        Assert.Equal(["Sair"], QuestVisible(3, "dk", new QuestChoiceContext(QuestGameData, log, "outro")));
    }

    [Fact]
    public void QuestChoice_Deliver_AppearsOnlyWithEveryObjectiveDone()
    {
        var log = new Valdren.Shared.Quests.QuestLog();
        log.Start("entrega", [0]);
        var context = new QuestChoiceContext(QuestGameData, log, "ferreira");

        Assert.Equal(["Sair"], QuestVisible(3, "dk", context));

        log.SetProgress("entrega", 0, 1);
        Assert.Equal(["Entregar", "Sair"], QuestVisible(3, "dk", context));
    }
}
