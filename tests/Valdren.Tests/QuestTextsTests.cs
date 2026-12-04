using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;

namespace Valdren.Tests;

/// <summary>
/// Textos das missões no cliente (<see cref="QuestTexts"/>): um texto não
/// vazio para cada motivo de recusa, as linhas de objetivo dos cinco tipos com
/// os nomes de <c>data/</c> e o id como reserva, e os textos provisórios de
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-missoes.md</c>.
/// </summary>
public class QuestTextsTests
{
    [Fact]
    public void EveryQuestRejectReason_HasAText()
    {
        Assert.All(Enum.GetValues<QuestRejectReason>(), r => Assert.False(string.IsNullOrWhiteSpace(QuestTexts.Rejected(r)), r.ToString()));
    }

    [Fact]
    public void EveryGatherRejectReason_HasAText()
    {
        Assert.All(Enum.GetValues<GatherRejectReason>(), r => Assert.False(string.IsNullOrWhiteSpace(QuestTexts.GatherRejected(r)), r.ToString()));
    }

    [Fact]
    public void RejectTexts_AreTheProvisionalOnes()
    {
        Assert.Equal("Chegue mais perto.", QuestTexts.Rejected(QuestRejectReason.OutOfRange));
        Assert.Equal("Você já tem missões demais. Abandone uma no diário (L).", QuestTexts.Rejected(QuestRejectReason.TooManyActive));
        Assert.Equal("Inventário cheio: libere espaço para a recompensa.", QuestTexts.Rejected(QuestRejectReason.InventoryFull));
        Assert.Equal("Não foi possível concluir o pedido da missão.", QuestTexts.Rejected(QuestRejectReason.UnknownQuest));
        Assert.Equal("Não foi possível concluir o pedido da missão.", QuestTexts.Rejected(QuestRejectReason.Unknown));
        Assert.Equal("Chegue mais perto para pegar.", QuestTexts.GatherRejected(GatherRejectReason.OutOfRange));
        Assert.Equal("Você não precisa disto agora.", QuestTexts.GatherRejected(GatherRejectReason.NotNeeded));
        Assert.Equal("Inventário cheio.", QuestTexts.GatherRejected(GatherRejectReason.InventoryFull));
        Assert.Equal("Este item não é seu.", QuestTexts.GatherRejected(GatherRejectReason.NotYours));
        Assert.Equal("Não foi possível pegar.", QuestTexts.GatherRejected(GatherRejectReason.Unknown));
    }

    [Fact]
    public void ObjectiveLines_OfTheFiveTypes_UseTheNamesFromData()
    {
        var data = TestQuests.Data;

        Assert.Equal("Falar com Vigia de Teste", Line("teste-falar", 0, data));
        Assert.Equal("Falar com Vigia de Teste (feito)", Line("teste-falar", 1, data));
        Assert.Equal("Derrotar Rato de Teste: 1/2", Line("teste-derrotar", 1, data));
        Assert.Equal("Obter Pedra com Marca do Reino: 0/3", Line("teste-coletar", 0, data));
        Assert.Equal("Chegar ao lugar marcado no mapa", Line("teste-ir-ate", 0, data));
        Assert.Equal("Chegar ao lugar marcado no mapa (feito)", Line("teste-ir-ate", 1, data));
        Assert.Equal("Derrotar Chefe de Teste", Line("teste-chefe", 0, data));
        Assert.Equal("Derrotar Chefe de Teste (feito)", Line("teste-chefe", 1, data));
    }

    [Fact]
    public void ObjectiveLine_LimitsTheValueToTheCount()
    {
        Assert.Equal("Derrotar Rato de Teste: 2/2", Line("teste-derrotar", 7, TestQuests.Data));
        Assert.Equal("Derrotar Rato de Teste: 0/2", Line("teste-derrotar", -3, TestQuests.Data));
    }

    [Fact]
    public void ObjectiveLine_UnknownContent_UsesTheId()
    {
        Assert.Equal("Derrotar rato-de-teste: 1/2", Line("teste-derrotar", 1, null));
        Assert.Equal("Falar com vigia-de-teste", Line("teste-falar", 0, null));
        Assert.Equal(
            "Obter item-sumido: 0/1",
            QuestTexts.Objective(new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: "item-sumido"), 0, TestQuests.Data));
    }

    [Fact]
    public void Objectives_UsesZeroForMissingValues()
    {
        var quest = TestQuests.Get("teste-derrotar");

        Assert.Equal(["Derrotar Rato de Teste: 0/2"], QuestTexts.Objectives(quest, [], TestQuests.Data));
    }

    private static QuestData TwoStepQuest() => new(
        "teste-dois-passos",
        "Dois Passos",
        QuestCategory.Side,
        "Oferta.",
        "Progresso.",
        "Conclusão.",
        "vigia-de-teste",
        "vigia-de-teste",
        1,
        [],
        [
            new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "rato-de-teste", Count: 2),
            new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: "vigia-de-teste"),
        ]);

    [Fact]
    public void NextStep_IsTheFirstIncompleteObjective()
    {
        var quest = TwoStepQuest();

        Assert.Equal("Derrotar Rato de Teste: 0/2", QuestTexts.NextStep(quest, [], TestQuests.Data));
        Assert.Equal("Derrotar Rato de Teste: 1/2", QuestTexts.NextStep(quest, [1, 0], TestQuests.Data));
        Assert.Equal("Falar com Vigia de Teste", QuestTexts.NextStep(quest, [2, 0], TestQuests.Data));
    }

    [Fact]
    public void NextStep_UsesTheSameTextAsTheObjectiveLine()
    {
        var quest = TwoStepQuest();

        Assert.Equal(QuestTexts.Objectives(quest, [2, 0], null)[1], QuestTexts.NextStep(quest, [2, 0], null));
    }

    [Fact]
    public void NextStep_AllDone_IsReadyToDeliver()
    {
        var quest = TwoStepQuest();

        Assert.Equal("Pronta: fale com Vigia de Teste.", QuestTexts.NextStep(quest, [2, 1], TestQuests.Data));
        Assert.Equal(QuestTexts.ReadyToDeliver(quest, TestQuests.Data), QuestTexts.NextStep(quest, [5, 3], TestQuests.Data));
    }

    [Fact]
    public void ReadyToDeliver_NamesTheReceiver()
    {
        Assert.True(TestGameData.Real.TryGetQuest("coelhos-dos-pastos", out var quest));

        Assert.StartsWith("Pronta: fale com ", QuestTexts.ReadyToDeliver(quest, TestGameData.Real));
        Assert.Equal("Pronta: fale com mareth-ivenn.", QuestTexts.ReadyToDeliver(quest, null));
    }

    [Fact]
    public void NoticeTexts_AreTheProvisionalOnes()
    {
        Assert.Equal("Missão aceita: Carne para a Paliçada.", QuestTexts.Accepted(QuestTexts.QuestName("coelhos-dos-pastos", TestGameData.Real)));
        Assert.Equal("Carne para a Paliçada: objetivo cumprido.", QuestTexts.ObjectiveDone("Carne para a Paliçada"));
        Assert.Equal("Missão concluída: Carne para a Paliçada.", QuestTexts.Completed("Carne para a Paliçada"));
        Assert.Equal("Missão abandonada: Carne para a Paliçada.", QuestTexts.Abandoned("Carne para a Paliçada"));
        Assert.Equal(
            "Abandonar Carne para a Paliçada? Os itens desta missão saem do inventário.",
            QuestTexts.AbandonConfirm("Carne para a Paliçada"));
        Assert.Equal("sumida", QuestTexts.QuestName("sumida", TestGameData.Real));
        Assert.Equal("Nenhuma missão ativa.", QuestTexts.JournalEmpty);
        Assert.Equal("Diário de missões", QuestTexts.JournalTitle);
    }

    [Fact]
    public void Rewarded_ListsOnlyTheExistingParts()
    {
        var data = TestQuests.Data;

        Assert.Equal(
            "Missão concluída: Derrotar de Teste. Recompensa: 50 de experiência, 1× Espada de Desbravador.",
            QuestTexts.Rewarded(new QuestRewarded("teste-derrotar", 50, [new QuestRewardItemState("espada-de-desbravador", 1)]), data));
        Assert.Equal(
            "Missão concluída: Falar de Teste. Recompensa: 600 de experiência.",
            QuestTexts.Rewarded(new QuestRewarded("teste-falar", 600, []), data));
        Assert.Equal(
            "Missão concluída: Coletar de Teste. Recompensa: 1× Escudo de Tábuas.",
            QuestTexts.Rewarded(new QuestRewarded("teste-coletar", 0, [new QuestRewardItemState("escudo-de-tabuas", 1)]), data));
        Assert.Equal(
            "Missão concluída: Ir até de Teste.",
            QuestTexts.Rewarded(new QuestRewarded("teste-ir-ate", 0, []), data));
    }

    [Fact]
    public void CategoriesAndMarkers()
    {
        Assert.Equal("Principal", QuestTexts.Category(QuestCategory.Main));
        Assert.Equal("Secundária", QuestTexts.Category(QuestCategory.Side));
        Assert.Equal("Repetível", QuestTexts.Category(QuestCategory.Repeatable));
        Assert.Equal("!", QuestTexts.Marker(QuestMarker.Available));
        Assert.Equal("?", QuestTexts.Marker(QuestMarker.Deliverable));
        Assert.Equal(string.Empty, QuestTexts.Marker(QuestMarker.None));
    }

    private static string Line(string questId, int value, GameData? data) =>
        QuestTexts.Objective(TestQuests.Get(questId).Objectives[0], value, data);
}
