using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;

namespace Valdren.Tests;

/// <summary>
/// Regras puras das missões (<see cref="QuestRules"/> e <see cref="QuestLog"/>),
/// com as missões de teste de <c>GameData/missoes-de-teste/</c>: ordem das
/// recusas, visibilidade, marcador, avanço, <c>coletar</c> pelo inventário e o limite.
/// </summary>
public class QuestRulesTests
{
    private const string Giver = "contratante-de-teste";
    private const string Watcher = "vigia-de-teste";
    private const int Range = 3;

    private static GameData Data => TestQuests.Data;

    private static QuestData Quest(string id) => TestQuests.Get(id);

    private static QuestRejectReason? Accept(string? questId, QuestLog log, string? npc = Giver, int distance = 1, int level = 5)
    {
        Data.TryGetQuest(questId, out var quest);
        return QuestRules.CheckAccept(quest, npc, distance, Range, level, log);
    }

    private static QuestRejectReason? Deliver(string? questId, QuestLog log, string? npc = Giver, int distance = 1)
    {
        Data.TryGetQuest(questId, out var quest);
        return QuestRules.CheckDeliver(quest, npc, distance, Range, log);
    }

    private static QuestLog Full()
    {
        var log = new QuestLog();
        for (var i = 0; i < QuestRules.MaxActive; i++)
        {
            log.Start($"outra-{i}", [0]);
        }

        return log;
    }

    [Fact]
    public void MaxActive_IsTwenty()
    {
        Assert.Equal(20, QuestRules.MaxActive);
    }

    [Fact]
    public void Accept_Valid_HasNoReason()
    {
        Assert.Null(Accept("teste-derrotar", new QuestLog()));
    }

    [Fact]
    public void Accept_RefusalsFollowTheDocumentedOrder()
    {
        var log = new QuestLog();

        Assert.Equal(QuestRejectReason.UnknownQuest, Accept("sumida", log, npc: null, distance: int.MaxValue, level: 1));
        Assert.Equal(QuestRejectReason.OutOfRange, Accept("teste-derrotar", log, npc: Watcher, distance: 4));
        Assert.Equal(QuestRejectReason.WrongNpc, Accept("teste-derrotar", log, npc: Watcher));
        Assert.Equal(QuestRejectReason.WrongNpc, Accept("teste-derrotar", log, npc: null));

        log.Start("teste-derrotar", [0]);
        Assert.Equal(QuestRejectReason.AlreadyActive, Accept("teste-derrotar", log, level: 1));

        log.Complete("teste-derrotar");
        Assert.Equal(QuestRejectReason.AlreadyCompleted, Accept("teste-derrotar", log, level: 1));

        Assert.Equal(QuestRejectReason.LevelTooLow, Accept("teste-chefe", new QuestLog(), level: 1));
        Assert.Equal(QuestRejectReason.MissingPrerequisite, Accept("teste-chefe", new QuestLog(), level: 2));
        Assert.Null(Accept("teste-chefe", log, level: 2));
    }

    [Fact]
    public void Accept_WithTwentyActive_IsTooManyActive_AsTheLastRule()
    {
        var log = Full();

        Assert.Equal(QuestRejectReason.TooManyActive, Accept("teste-derrotar", log));
        Assert.Equal(QuestRejectReason.WrongNpc, Accept("teste-derrotar", log, npc: Watcher));
        Assert.True(QuestRules.CanOfferAccept(Quest("teste-derrotar"), Giver, 1, log));
    }

    [Fact]
    public void Accept_RepeatableCompleted_CanBeAcceptedAgain()
    {
        var log = new QuestLog();
        log.Start("teste-carta", [1]);
        log.Complete("teste-carta");

        Assert.True(log.IsCompleted("teste-carta"));
        Assert.Null(Accept("teste-carta", log));

        log.Start("teste-carta", [0]);
        Assert.True(log.IsCompleted("teste-carta"));
        Assert.True(log.IsActive("teste-carta"));
        Assert.Equal(QuestRejectReason.AlreadyActive, Accept("teste-carta", log));
    }

    [Fact]
    public void Deliver_RefusalsFollowTheDocumentedOrder()
    {
        var log = new QuestLog();

        Assert.Equal(QuestRejectReason.UnknownQuest, Deliver(null, log));
        Assert.Equal(QuestRejectReason.OutOfRange, Deliver("teste-derrotar", log, npc: Watcher, distance: 10));
        Assert.Equal(QuestRejectReason.WrongNpc, Deliver("teste-derrotar", log, npc: Watcher));
        Assert.Equal(QuestRejectReason.NotActive, Deliver("teste-derrotar", log));

        log.Start("teste-derrotar", [1]);
        Assert.Equal(QuestRejectReason.ObjectivesIncomplete, Deliver("teste-derrotar", log));

        log.SetProgress("teste-derrotar", 0, 2);
        Assert.Null(Deliver("teste-derrotar", log));
    }

    [Fact]
    public void Offers_FollowTheVisibilityRules()
    {
        var log = new QuestLog();
        var defeat = Quest("teste-derrotar");

        Assert.True(QuestRules.CanOfferAccept(defeat, Giver, 1, log));
        Assert.False(QuestRules.CanOfferAccept(defeat, Watcher, 1, log));
        Assert.False(QuestRules.CanOfferAccept(null, Giver, 1, log));
        Assert.False(QuestRules.CanOfferDeliver(defeat, Giver, log));

        log.Start(defeat.Id, [2]);
        Assert.False(QuestRules.CanOfferAccept(defeat, Giver, 1, log));
        Assert.True(QuestRules.CanOfferDeliver(defeat, Giver, log));
        Assert.False(QuestRules.CanOfferDeliver(defeat, Watcher, log));
    }

    [Fact]
    public void Marker_DeliverableWinsOverAvailable_AndNoneWithoutQuests()
    {
        var log = new QuestLog();

        Assert.Equal(QuestMarker.Available, QuestRules.MarkerFor(Data, Giver, 1, log));
        Assert.Equal(QuestMarker.None, QuestRules.MarkerFor(Data, Watcher, 1, log));

        log.Start("teste-derrotar", [2]);
        Assert.Equal(QuestMarker.Deliverable, QuestRules.MarkerFor(Data, Giver, 1, log));

        var all = new QuestLog(completed: Data.Quests.Where(q => q.GiverNpcId == Giver).Select(q => q.Id));
        Assert.Equal(QuestMarker.Available, QuestRules.MarkerFor(Data, Giver, 1, all));
        all.Start("teste-carta", [0]);
        Assert.Equal(QuestMarker.None, QuestRules.MarkerFor(Data, Giver, 1, all));
    }

    [Fact]
    public void InitialProgress_CollectComesFromTheInventory()
    {
        Assert.Equal([0], QuestRules.InitialProgress(Quest("teste-derrotar"), _ => 99));
        Assert.Equal([2], QuestRules.InitialProgress(Quest("teste-coletar"), id => id == "pedra-com-marca" ? 2 : 0));
        Assert.Equal([3], QuestRules.InitialProgress(Quest("teste-coletar"), _ => 7));
    }

    [Fact]
    public void Advance_MatchingIncompleteObjectives_StopsAtTheCount()
    {
        var log = new QuestLog();
        log.Start("teste-derrotar", [0]);
        log.Start("teste-falar", [0]);

        bool Rat(QuestObjectiveData o) => o.MonsterId == "rato-de-teste";

        Assert.Equal([new QuestProgressChange("teste-derrotar", 0, 1, false)], QuestRules.Advance(Data, log, Rat));
        Assert.Equal([new QuestProgressChange("teste-derrotar", 0, 2, true)], QuestRules.Advance(Data, log, Rat));
        Assert.Empty(QuestRules.Advance(Data, log, Rat));
        Assert.True(log.TryGetProgress("teste-derrotar", out var progress));
        Assert.Equal([2], progress);
        Assert.True(log.TryGetProgress("teste-falar", out var talk));
        Assert.Equal([0], talk);
    }

    [Fact]
    public void Advance_NeverMatchesCollect()
    {
        var log = new QuestLog();
        log.Start("teste-coletar", [0]);

        Assert.Empty(QuestRules.Advance(Data, log, _ => true));
    }

    [Fact]
    public void RecountCollect_FollowsTheInventoryUpAndDown()
    {
        var log = new QuestLog();
        log.Start("teste-coletar", [0]);

        Assert.Equal(
            [new QuestProgressChange("teste-coletar", 0, 3, true)],
            QuestRules.RecountCollect(Data, log, "pedra-com-marca", 5));
        Assert.Empty(QuestRules.RecountCollect(Data, log, "pedra-com-marca", 4));
        Assert.Equal(
            [new QuestProgressChange("teste-coletar", 0, 1, true)],
            QuestRules.RecountCollect(Data, log, "pedra-com-marca", 1));
        Assert.Empty(QuestRules.RecountCollect(Data, log, "carta-do-comprador", 1));
    }

    [Fact]
    public void NeedsItemAndDropChances_OnlyWithIncompleteCollect()
    {
        var log = new QuestLog();

        Assert.False(QuestRules.NeedsItem(Data, log, "pedra-com-marca"));
        Assert.Empty(QuestRules.DropChances(Data, log, "rato-de-teste"));

        log.Start("teste-coletar", [2]);
        Assert.True(QuestRules.NeedsItem(Data, log, "pedra-com-marca"));
        Assert.Equal([("pedra-com-marca", 50)], QuestRules.DropChances(Data, log, "rato-de-teste"));
        Assert.Empty(QuestRules.DropChances(Data, log, "chefe-de-teste"));

        log.SetProgress("teste-coletar", 0, 3);
        Assert.False(QuestRules.NeedsItem(Data, log, "pedra-com-marca"));
        Assert.Empty(QuestRules.DropChances(Data, log, "rato-de-teste"));
    }

    [Fact]
    public void Normalize_ResetsWrongSizeClampsAndRecountsCollect()
    {
        var defeat = Quest("teste-derrotar");

        Assert.Equal([2], QuestRules.Normalize(defeat, [9], _ => 0, out var clamped));
        Assert.False(clamped);
        Assert.Equal([0], QuestRules.Normalize(defeat, [-4], _ => 0, out _));
        Assert.Equal([0], QuestRules.Normalize(defeat, [1, 1], _ => 0, out var reset));
        Assert.True(reset);
        Assert.Equal([2], QuestRules.Normalize(Quest("teste-coletar"), [0], _ => 2, out _));
        Assert.Equal([3], QuestRules.Normalize(Quest("teste-coletar"), [], _ => 8, out var resetCollect));
        Assert.True(resetCollect);
    }

    [Fact]
    public void QuestLog_CompleteMovesToCompleted_RemoveDropsTheProgress()
    {
        var log = new QuestLog([new QuestProgressEntry("b", [1]), new QuestProgressEntry("a", [0, 2])], ["z"]);

        Assert.Equal(["a", "b"], log.ActiveIds);
        Assert.Equal(
            [new QuestProgressEntry("a", [0, 2]), new QuestProgressEntry("b", [1])],
            log.ActiveEntries());
        Assert.False(log.SetProgress("a", 5, 1));
        Assert.False(log.SetProgress("a", 1, 2));
        Assert.True(log.SetProgress("a", 1, 3));

        Assert.True(log.Complete("a"));
        Assert.False(log.Complete("a"));
        Assert.Equal(["a", "z"], log.CompletedIds);
        Assert.True(log.Remove("b"));
        Assert.False(log.IsCompleted("b"));
        Assert.Equal(0, log.ActiveCount);
    }

    /// <summary>Missão de recompensa por classe (tarefa 8.4a), montada à mão.</summary>
    private static QuestData ClassRewardQuest() => new(
        "por-classe",
        "Por Classe",
        QuestCategory.Main,
        "Oferta.",
        "Andamento.",
        "Conclusão.",
        Giver,
        Giver,
        1,
        [],
        [new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: "pedra-com-marca", Count: 2)],
        new QuestRewardData(
            10,
            [
                new QuestRewardItemData("cota-da-palicada", 1, "dk"),
                new QuestRewardItemData("gibao-de-tharn", 1),
                new QuestRewardItemData("gibao-do-rastreador", 1, "arqueiro"),
                new QuestRewardItemData("capa-da-palicada", 1, "dk"),
                new QuestRewardItemData("calcas-de-lavrador", 2),
            ]));

    [Fact]
    public void RewardItemsFor_GivesTheClassItemsAndTheOnesWithoutClass_InFileOrder()
    {
        var quest = ClassRewardQuest();

        Assert.Equal(
            ["cota-da-palicada", "gibao-de-tharn", "capa-da-palicada", "calcas-de-lavrador"],
            QuestRules.RewardItemsFor(quest, "dk").Select(i => i.ItemId));
        Assert.Equal(
            ["gibao-de-tharn", "gibao-do-rastreador", "calcas-de-lavrador"],
            QuestRules.RewardItemsFor(quest, "arqueiro").Select(i => i.ItemId));
        Assert.Equal(
            ["gibao-de-tharn", "calcas-de-lavrador"],
            QuestRules.RewardItemsFor(quest, "mago").Select(i => i.ItemId));

        // Comparação ordinal: outra caixa não é a mesma classe.
        Assert.Equal(
            ["gibao-de-tharn", "calcas-de-lavrador"],
            QuestRules.RewardItemsFor(quest, "DK").Select(i => i.ItemId));

        // Sem classe: só os itens sem classId.
        Assert.Equal(
            ["gibao-de-tharn", "calcas-de-lavrador"],
            QuestRules.RewardItemsFor(quest, null).Select(i => i.ItemId));
    }

    [Fact]
    public void DeliveryExchange_AddsOnlyTheClassRewards()
    {
        var quest = ClassRewardQuest();

        var (remove, add) = QuestRules.DeliveryExchange(quest, "arqueiro");
        Assert.Equal([("pedra-com-marca", 2)], remove);
        Assert.Equal([("gibao-de-tharn", 1), ("gibao-do-rastreador", 1), ("calcas-de-lavrador", 2)], add);

        var (removeNone, addNone) = QuestRules.DeliveryExchange(quest, null);
        Assert.Equal([("pedra-com-marca", 2)], removeNone);
        Assert.Equal([("gibao-de-tharn", 1), ("calcas-de-lavrador", 2)], addNone);

        // Sem classId em nenhum item, todas as classes recebem tudo.
        var plain = Quest("teste-derrotar");
        Assert.Equal(
            plain.RewardsOrNone.Items.Select(i => (i.ItemId, i.Quantity)),
            QuestRules.DeliveryExchange(plain, "mago").Add);
    }
}
