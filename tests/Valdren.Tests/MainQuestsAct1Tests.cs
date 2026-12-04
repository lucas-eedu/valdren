using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// As missões do ato 1, "Chegada" (tarefa 8.4a), com os dados de
/// <c>data/</c>: as 5 missões encadeadas (as 4 da Capitã e a erva do Irmão
/// Doran, incorporada à cadeia na #222), os alvos nas zonas certas, a
/// recompensa por classe da última (o set do nível 5) e o percurso do ato
/// inteiro sem rede, nas zonas reais da Vila de Tharn e dos Pastos do Moinho.
/// Valores provisórios em <c>docs/design/2026-12-03-valores-provisorios-cadeia-principal.md</c>.
/// </summary>
public class MainQuestsAct1Tests
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";
    private const string Mareth = "mareth-ivenn";
    private const string Doran = "irmao-doran";
    private const string Olna = "olna-ferreira";
    private const string Stone = "pedra-trabalhada";
    private const string Herb = "erva-de-cicatriz";

    /// <summary>As 5 missões, na ordem do ato: quem dá, quem recebe, nível mínimo e experiência.</summary>
    private static readonly (string Id, string Giver, string Receiver, int MinLevel, long Experience)[] Act =
    [
        ("chegada-a-tharn", Mareth, Mareth, 1, 100),
        ("coelhos-dos-pastos", Mareth, Mareth, 1, 150),
        ("erva-para-o-templo", Doran, Doran, 2, 200),
        ("a-carroca-roubada", Mareth, Mareth, 2, 350),
        ("ferro-e-pedra", Mareth, Olna, 3, 600),
    ];

    /// <summary>O set do nível 5 de cada classe (elmo, torso, perna, luva, bota, capa).</summary>
    private static readonly Dictionary<string, string[]> Level5Sets = new(StringComparer.Ordinal)
    {
        ["dk"] = ["elmo-da-palicada", "cota-da-palicada", "perneiras-da-palicada", "luvas-da-palicada", "botas-da-palicada", "capa-da-palicada"],
        ["arqueiro"] = ["capuz-do-rastreador", "gibao-do-rastreador", "calcas-do-rastreador", "luvas-do-rastreador", "botas-do-rastreador", "capa-do-rastreador"],
        ["mago"] = ["capuz-do-erudito", "tunica-do-erudito", "calcas-do-erudito", "luvas-do-erudito", "botas-do-erudito", "manto-do-erudito"],
        ["healer"] = ["capuz-do-peregrino", "tunica-do-peregrino", "calcas-do-peregrino", "luvas-do-peregrino", "botas-do-peregrino", "manto-do-peregrino"],
    };

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    private static ZoneMap Map(string zoneId) => TmjZoneReader.ReadFile(Path.Combine(ZonesDir, zoneId + ".tmj"));

    private static QuestData Quest(string id)
    {
        Assert.True(TestGameData.Real.TryGetQuest(id, out var quest), $"Missão '{id}' fora de data/quests.json.");
        return quest;
    }

    // Dados

    [Fact]
    public void Act1_HasTheFiveQuestsChainedInOrder()
    {
        // As 5 primeiras principais do arquivo; as do ato 2 (tarefa 8.4b) vêm depois.
        var main = TestGameData.Real.Quests.Where(q => q.Category == QuestCategory.Main).Take(Act.Length).ToArray();

        Assert.Equal(Act.Select(a => a.Id), main.Select(q => q.Id));
        Assert.Empty(main[0].RequiredQuests);
        for (var i = 1; i < main.Length; i++)
        {
            Assert.Equal([main[i - 1].Id], main[i].RequiredQuests);
        }
    }

    [Fact]
    public void Act1_TextsGiversLevelsAndExperience()
    {
        foreach (var (id, giver, receiver, minLevel, experience) in Act)
        {
            var quest = Quest(id);
            Assert.False(string.IsNullOrWhiteSpace(quest.Name), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.OfferText), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.ProgressText), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.CompletionText), id);
            Assert.Equal((giver, receiver), (quest.GiverNpcId, quest.ReceiverNpcId));
            Assert.Equal(minLevel, quest.MinLevel);
            Assert.InRange(quest.MinLevel, 1, 3);
            Assert.Equal(experience, quest.RewardsOrNone.Experience);
        }

        Assert.Equal(1400, Act.Sum(a => a.Experience));
    }

    [Fact]
    public void Act1_ObjectivesUseTalkDefeatGoToAndCollect()
    {
        Assert.Equal(
            [
                new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: Doran),
                new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: Olna),
            ],
            Quest("chegada-a-tharn").Objectives);
        Assert.Equal(
            [new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "coelho-de-chifre", Count: 5)],
            Quest("coelhos-dos-pastos").Objectives);
        Assert.Equal(
            [new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: Herb, Count: 4)],
            Quest("erva-para-o-templo").Objectives);
        Assert.Equal(
            [
                new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "saqueador", Count: 6),
                new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: "carroca-roubada"),
            ],
            Quest("a-carroca-roubada").Objectives);
        var collect = Assert.Single(Quest("ferro-e-pedra").Objectives);
        Assert.Equal((QuestObjectiveType.Collect, Stone, 3), (collect.Type, collect.ItemId, collect.Count));
        Assert.Empty(collect.DropsOrEmpty);

        Assert.Equal(
            [QuestObjectiveType.Talk, QuestObjectiveType.Defeat, QuestObjectiveType.Collect, QuestObjectiveType.GoTo],
            Act.SelectMany(a => Quest(a.Id).Objectives).Select(o => o.Type).Distinct().Order());
    }

    [Fact]
    public void Act1_TheWorkedStoneIsAStackableQuestItem()
    {
        Assert.True(TestGameData.Real.TryGetItem(Stone, out var item));
        Assert.Equal(("Pedra Trabalhada", ItemType.Quest, true, 20), (item.Name, item.Type, item.Stackable, item.MaxStack));
    }

    /// <summary>
    /// O alvo de cada objetivo está na zona certa: os NPCs de <c>falar</c> na
    /// Vila; os monstros, o local, as pedras e a erva nos Pastos.
    /// </summary>
    [Fact]
    public void Act1_ObjectiveTargetsAreInTheRightZone()
    {
        var vila = Map(Vila).Points;
        var pastos = Map(Pastos).Points;

        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Doran);
        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Olna);
        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Mareth);
        Assert.Contains(pastos, p => p.Type == ZonePointType.Monster && p.Id == "coelho-de-chifre");
        Assert.Contains(pastos, p => p.Type == ZonePointType.Monster && p.Id == "saqueador");
        Assert.Single(pastos, p => p.Type == ZonePointType.Local && p.Id == "carroca-roubada");
        Assert.Equal(4, pastos.Count(p => p.Type == ZonePointType.Gather && p.Id == Stone));
        Assert.Equal(4, pastos.Count(p => p.Type == ZonePointType.Gather && p.Id == Herb));
    }

    /// <summary>
    /// Aceitar fica no nó inicial de quem dá; entregar, no de quem recebe;
    /// o "Até logo." continua a última escolha dos dois nós.
    /// </summary>
    [Fact]
    public void Act1_AcceptInTheGiverStartNode_DeliverInTheReceiverStartNode()
    {
        DialogNodeData StartOf(string npcId)
        {
            Assert.True(TestGameData.Real.TryGetNpc(npcId, out var npc), npcId);
            Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var start), npc.DialogId);
            return start;
        }

        foreach (var (id, giver, receiver, _, _) in Act)
        {
            Assert.Single(StartOf(giver).Choices, c => c.ActionId == DialogActionIds.AcceptQuest && c.QuestId == id);
            Assert.Single(StartOf(receiver).Choices, c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
            Assert.Single(TestGameData.Real.Dialogs.SelectMany(d => d.Choices), c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
        }

        Assert.Equal(DialogActionIds.Close, StartOf(Mareth).Choices[^1].ActionId);
        Assert.Equal(DialogActionIds.Close, StartOf(Doran).Choices[^1].ActionId);
        Assert.Equal(DialogActionIds.Close, StartOf(Olna).Choices[^1].ActionId);
    }

    /// <summary>
    /// A última missão dá as 24 peças do set do nível 5 (6 por classe, na
    /// ordem dk, arqueiro, mago, healer), cada uma com o <c>classId</c> da
    /// sua classe; cada classe recebe só as 6 dela.
    /// </summary>
    [Fact]
    public void LastQuest_RewardsTheLevel5SetOfEachClass()
    {
        var quest = Quest("ferro-e-pedra");

        Assert.Equal(
            Level5Sets.SelectMany(pair => pair.Value.Select(itemId => new QuestRewardItemData(itemId, 1, pair.Key))),
            quest.RewardsOrNone.Items);
        foreach (var (classId, set) in Level5Sets)
        {
            Assert.Equal(set, QuestRules.RewardItemsFor(quest, classId).Select(i => i.ItemId));
            Assert.All(set, itemId =>
            {
                Assert.True(TestGameData.Real.TryGetItem(itemId, out var item), itemId);
                Assert.Equal(ItemType.Equipment, item.Type);
                Assert.Equal(5, item.Equipment!.RequiredLevel);
                Assert.Contains(classId, item.Equipment.AllowedClasses);
            });
        }

        Assert.Empty(QuestRules.RewardItemsFor(quest, null));

        // Antes da última, só os tônicos da #233: 5 de cada na chegada e 5
        // tônicos de cicatriz nos coelhos; as outras não dão item.
        Assert.Equal(
            [new QuestRewardItemData("tonico-de-cicatriz", 5), new QuestRewardItemData("infusao-de-vigilia", 5)],
            Quest("chegada-a-tharn").RewardsOrNone.Items);
        Assert.Equal([new QuestRewardItemData("tonico-de-cicatriz", 5)], Quest("coelhos-dos-pastos").RewardsOrNone.Items);
        Assert.All(
            Act.SkipLast(1).Where(a => a.Id is not ("chegada-a-tharn" or "coelhos-dos-pastos")),
            a => Assert.Empty(Quest(a.Id).RewardsOrNone.Items));
    }

    // Percurso do ato, sem rede

    /// <summary>
    /// Um personagem de cada classe aceita, cumpre e entrega as 5 missões em
    /// ordem, com os dados reais e as zonas reais da Vila e dos Pastos (o mesmo
    /// <see cref="QuestLog"/> e o mesmo <see cref="Valdren.Shared.Items.Inventory"/>
    /// nas duas, como na troca de zona). No fim tem as 6 peças do set do nível 5
    /// da classe e nenhuma das outras classes.
    /// </summary>
    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void Act1_Walkthrough_EndsWithTheLevel5SetOfTheClass(string classId)
    {
        var run = new QuestWalkthrough(classId, [Vila, Pastos]);

        // 1. A Leva do Sul: a Capitã manda falar com o Doran e com a Olna.
        run.Choose(Mareth, "Cheguei com a leva do sul.");
        Assert.True(run.Log.IsActive("chegada-a-tharn"));
        run.Talk(Doran);
        run.Talk(Olna);
        run.Choose(Mareth, "Falei com o templo e com a forja.");

        // 2. Carne para a Paliçada: 5 coelhos nos Pastos.
        run.Choose(Mareth, "Há trabalho nos pastos?");
        run.GoToPastos();
        for (var i = 0; i < 5; i++)
        {
            run.Kill("coelho-de-chifre");
        }

        run.GoToVila();
        run.Choose(Mareth, "Os coelhos foram abatidos.");

        // 3. Erva para o Templo: 4 maços de erva-de-cicatriz nos Pastos, para o Doran.
        run.Choose(Doran, "Faltam curativos?");
        run.GoToPastos();
        for (var i = 0; i < 4; i++)
        {
            run.Gather(Herb);
        }

        run.GoToVila();
        run.Choose(Doran, "Trouxe a erva-de-cicatriz.");
        Assert.Equal(0, run.Inventory.CountOf(Herb));

        // 4. A Carroça Roubada: 6 saqueadores e o local da carroça.
        run.Choose(Mareth, "O que houve com as carroças?");
        run.GoToPastos();
        for (var i = 0; i < 6; i++)
        {
            run.Kill("saqueador");
        }

        Assert.Equal([6, 0], Assert.Single(run.Log.ActiveEntries()).Progress);
        run.WalkIntoLocal(Pastos, "carroca-roubada");
        Assert.Equal([6, 1], Assert.Single(run.Log.ActiveEntries()).Progress);
        run.GoToVila();
        run.Choose(Mareth, "Achei a carroça.");

        // 5. Ferro e Pedra: 3 pedras trabalhadas junto da carroça, entregues à Olna.
        run.Choose(Mareth, "O que a carroça levava?");
        run.GoToPastos();
        for (var i = 0; i < 3; i++)
        {
            run.Gather(Stone);
        }

        Assert.Equal(3, run.Inventory.CountOf(Stone));
        run.GoToVila();
        run.Choose(Olna, "A Capitã mandou mostrar estas pedras.");

        Assert.Equal(Act.Select(a => a.Id).Order(StringComparer.Ordinal), run.Log.CompletedIds.Order(StringComparer.Ordinal));
        Assert.Equal(0, run.Log.ActiveCount);
        Assert.All(Level5Sets[classId], itemId => Assert.Equal(1, run.Inventory.CountOf(itemId)));
        Assert.All(
            Level5Sets.Where(pair => pair.Key != classId).SelectMany(pair => pair.Value),
            itemId => Assert.Equal(0, run.Inventory.CountOf(itemId)));
        Assert.Equal(0, run.Inventory.CountOf(Stone));

        // As recompensas, na ordem das entregas; a última lista só as 6 peças da
        // classe (é o que vira o QuestRewarded no passo do ciclo).
        Assert.Equal(Act.Select(a => (a.Id, a.Experience)), run.Rewards.Select(r => (r.QuestId, r.Experience)));
        var last = run.Rewards[^1];
        Assert.Equal(Level5Sets[classId].Select(itemId => new QuestRewardItemData(itemId, 1, classId)), last.Items);
        Assert.Equal(
            new QuestRewarded("ferro-e-pedra", 600, Level5Sets[classId].Select(itemId => new QuestRewardItemState(itemId, 1)).ToArray()),
            new QuestRewarded(last.QuestId, last.Experience, last.Items.Select(i => new QuestRewardItemState(i.ItemId, i.Quantity)).ToArray()));
    }

}
