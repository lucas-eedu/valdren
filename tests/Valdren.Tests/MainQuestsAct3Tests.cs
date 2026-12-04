using Valdren.Shared.Data;
using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// As missões principais do ato 3, "O Sinal nas Colinas" (tarefa 8.4c), com os
/// dados de <c>data/</c>: as 4 missões encadeadas à <c>as-marcas-da-carta</c>, o
/// sinal do culto na torre, os mortos das Granjas, o rastro até o santuário da
/// Orla, o Arauto Cinzento como objetivo <c>chefe</c>, o fragmento que cai dele,
/// a recompensa por classe da última (o set e a arma do nível 10) e o percurso
/// do ato inteiro sem rede, nas zonas reais da Vila de Tharn, das Colinas do
/// Vigia, das Granjas Queimadas e da Orla da Mata. Valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-missoes-ato-3.md</c>.
/// </summary>
public class MainQuestsAct3Tests
{
    private const string Vila = QuestWalkthrough.Vila;
    private const string Colinas = QuestWalkthrough.Colinas;
    private const string Granjas = QuestWalkthrough.Granjas;
    private const string Orla = QuestWalkthrough.Orla;
    private const string Mareth = "mareth-ivenn";
    private const string Dead = "morto-das-granjas";
    private const string Acolyte = "acolito-do-culto";
    private const string Herald = "arauto-cinzento";
    private const string Sign = "sinal-do-culto";
    private const string Fragment = "fragmento-de-metal-escuro";
    private const string Tower = "torre-de-vigia";
    private const string Cemetery = "cemiterio-das-granjas";
    private const string Shrine = "santuario-da-orla";

    /// <summary>As 8 principais dos atos 1 e 2, já concluídas no começo do percurso.</summary>
    private static readonly string[] Acts1And2 =
    [
        "chegada-a-tharn", "coelhos-dos-pastos", "a-carroca-roubada", "ferro-e-pedra",
        "olhos-sobre-o-vau", "o-acampamento-do-vau", "o-meio-nome", "as-marcas-da-carta",
    ];

    /// <summary>As 4 principais, na ordem do ato: quem dá, quem recebe, nível mínimo e experiência.</summary>
    private static readonly (string Id, string Giver, string Receiver, int MinLevel, long Experience)[] Act =
    [
        ("o-sinal-nas-colinas", Mareth, Mareth, 7, 1500),
        ("os-mortos-das-granjas", Mareth, Mareth, 7, 2000),
        ("o-rastro-ate-a-mata", Mareth, Mareth, 8, 2300),
        ("o-arauto-cinzento", Mareth, Mareth, 9, 3000),
    ];

    /// <summary>O set e a arma do nível 10 de cada classe (com o escudo do DK e do Healer).</summary>
    private static readonly Dictionary<string, string[]> Level10Items = new(StringComparer.Ordinal)
    {
        ["dk"] =
        [
            "elmo-da-vigilia", "couraca-da-vigilia", "grevas-da-vigilia", "manoplas-da-vigilia",
            "botas-da-vigilia", "manto-da-vigilia", "espada-da-vigilia", "escudo-da-vigilia",
        ],
        ["arqueiro"] =
        [
            "elmo-da-orla", "cota-da-orla", "perneiras-da-orla", "bracadeiras-da-orla",
            "botas-da-orla", "capa-da-orla", "arco-da-orla",
        ],
        ["mago"] =
        [
            "capuz-da-brasa", "veste-da-brasa", "calcas-da-brasa", "luvas-da-brasa",
            "botas-da-brasa", "manto-da-brasa", "cajado-da-brasa",
        ],
        ["healer"] =
        [
            "elmo-do-relicario", "cota-do-relicario", "perneiras-do-relicario", "luvas-do-relicario",
            "botas-do-relicario", "manto-do-relicario", "cetro-do-relicario", "escudo-do-relicario",
        ],
    };

    private static QuestData Quest(string id)
    {
        Assert.True(TestGameData.Real.TryGetQuest(id, out var quest), $"Missão '{id}' fora de data/quests.json.");
        return quest;
    }

    // Dados

    [Fact]
    public void Act3_HasTheFourMainQuestsChainedAfterTheLastOfAct2()
    {
        var main = TestGameData.Real.Quests.Where(q => q.Category == QuestCategory.Main).ToArray();

        Assert.Equal(Acts1And2.Concat(Act.Select(a => a.Id)), main.Select(q => q.Id));
        var act = main.Skip(Acts1And2.Length).ToArray();
        Assert.Equal(["as-marcas-da-carta"], act[0].RequiredQuests);
        for (var i = 1; i < act.Length; i++)
        {
            Assert.Equal([act[i - 1].Id], act[i].RequiredQuests);
        }
    }

    [Fact]
    public void Act3_TextsGiversLevelsAndExperience()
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
            Assert.InRange(quest.MinLevel, 7, 10);
            Assert.Equal(experience, quest.RewardsOrNone.Experience);
        }

        Assert.Equal(8800, Act.Sum(a => a.Experience));
    }

    [Fact]
    public void Act3_ObjectivesUseGoToCollectDefeatAndBoss()
    {
        Assert.Equal(
            [
                new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: Tower),
                new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: Sign, Count: 1),
            ],
            Quest("o-sinal-nas-colinas").Objectives);
        Assert.Empty(Quest("o-sinal-nas-colinas").Objectives[1].DropsOrEmpty);
        Assert.Equal(
            [
                new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: Dead, Count: 6),
                new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: Cemetery),
            ],
            Quest("os-mortos-das-granjas").Objectives);
        Assert.Equal(
            [
                new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: Acolyte, Count: 6),
                new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: Shrine),
            ],
            Quest("o-rastro-ate-a-mata").Objectives);

        var herald = Quest("o-arauto-cinzento").Objectives;
        Assert.Equal(2, herald.Count);
        Assert.Equal(new QuestObjectiveData(QuestObjectiveType.Boss, MonsterId: Herald), herald[0]);
        Assert.Equal((QuestObjectiveType.Collect, Fragment, 1), (herald[1].Type, herald[1].ItemId, herald[1].Count));
        var drop = Assert.Single(herald[1].DropsOrEmpty);
        Assert.Equal((Herald, 100), (drop.MonsterId, drop.ChancePercent));

        Assert.True(TestGameData.Real.TryGetMonster(Herald, out var boss));
        Assert.True(boss.Boss);
    }

    /// <summary>
    /// O sinal e o fragmento são itens de missão não empilháveis, cada um
    /// coletado por uma só missão e recompensa de nenhuma.
    /// </summary>
    [Theory]
    [InlineData(Sign, "Sinal do Culto", "o-sinal-nas-colinas")]
    [InlineData(Fragment, "Fragmento de Metal Escuro", "o-arauto-cinzento")]
    public void Act3_QuestItemsBelongToASingleQuest(string itemId, string name, string questId)
    {
        Assert.True(TestGameData.Real.TryGetItem(itemId, out var item));
        Assert.Equal((name, ItemType.Quest, false, 1), (item.Name, item.Type, item.Stackable, item.MaxStack));

        Assert.Equal(
            [questId],
            TestGameData.Real.Quests
                .Where(q => q.Objectives.Any(o => o.Type == QuestObjectiveType.Collect && o.ItemId == itemId))
                .Select(q => q.Id));
        Assert.DoesNotContain(TestGameData.Real.Quests.SelectMany(q => q.RewardsOrNone.Items), i => i.ItemId == itemId);
    }

    /// <summary>
    /// O alvo de cada objetivo está na zona certa: a torre e o sinal nas
    /// Colinas; o cemitério e os mortos nas Granjas; o santuário, os acólitos e
    /// um único Arauto na Orla; a Capitã na Vila.
    /// </summary>
    [Fact]
    public void Act3_ObjectiveTargetsAreInTheRightZone()
    {
        var vila = QuestWalkthrough.Map(Vila).Points;
        var colinas = QuestWalkthrough.Map(Colinas).Points;
        var granjas = QuestWalkthrough.Map(Granjas).Points;
        var orla = QuestWalkthrough.Map(Orla).Points;

        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Mareth);
        Assert.Single(colinas, p => p.Type == ZonePointType.Local && p.Id == Tower);
        Assert.Contains(colinas, p => p.Type == ZonePointType.Gather && p.Id == Sign);
        Assert.Single(granjas, p => p.Type == ZonePointType.Local && p.Id == Cemetery);
        Assert.Contains(granjas, p => p.Type == ZonePointType.Monster && p.Id == Dead);
        Assert.Single(orla, p => p.Type == ZonePointType.Local && p.Id == Shrine);
        Assert.Contains(orla, p => p.Type == ZonePointType.Monster && p.Id == Acolyte);
        Assert.Single(orla, p => p.Type == ZonePointType.Monster && p.Id == Herald);
    }

    /// <summary>
    /// Aceitar e entregar das 4 ficam no nó inicial da Capitã; cada uma tem um
    /// só entregar em todos os diálogos; o "Até logo." continua a última escolha.
    /// </summary>
    [Fact]
    public void Act3_AcceptAndDeliverInTheCaptainStartNode()
    {
        Assert.True(TestGameData.Real.TryGetNpc(Mareth, out var npc));
        Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var start));
        Assert.Equal("mareth-boas-vindas", start.Id);

        foreach (var (id, _, _, _, _) in Act)
        {
            Assert.Single(start.Choices, c => c.ActionId == DialogActionIds.AcceptQuest && c.QuestId == id);
            Assert.Single(start.Choices, c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
            Assert.Single(TestGameData.Real.Dialogs.SelectMany(d => d.Choices), c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
        }

        Assert.Equal(("Até logo.", DialogActionIds.Close), (start.Choices[^1].Text, start.Choices[^1].ActionId));
    }

    /// <summary>
    /// A <c>o-arauto-cinzento</c> dá o set e a arma do nível 10 de cada classe,
    /// com <c>classId</c>, e cada classe recebe só os seus; as outras 3 não dão item.
    /// </summary>
    [Fact]
    public void Act3_TheHeraldGivesTheLevel10SetAndWeaponOfTheClass()
    {
        var quest = Quest("o-arauto-cinzento");

        Assert.Equal(
            Level10Items.SelectMany(pair => pair.Value.Select(itemId => new QuestRewardItemData(itemId, 1, pair.Key))),
            quest.RewardsOrNone.Items);
        foreach (var (classId, items) in Level10Items)
        {
            Assert.Equal(items, QuestRules.RewardItemsFor(quest, classId).Select(i => i.ItemId));
            Assert.All(items, itemId =>
            {
                Assert.True(TestGameData.Real.TryGetItem(itemId, out var item), itemId);
                Assert.Equal(ItemType.Equipment, item.Type);
                Assert.Equal(10, item.Equipment!.RequiredLevel);
                Assert.Contains(classId, item.Equipment.AllowedClasses);
            });
        }

        Assert.Empty(QuestRules.RewardItemsFor(quest, null));
        Assert.All(Act.Take(3), a => Assert.Empty(Quest(a.Id).RewardsOrNone.Items));
    }

    /// <summary>
    /// Os textos plantam o culto, os mortos que se levantam, o fragmento da
    /// coroa e a pergunta de quem paga pelas pedras, sem responder nenhuma delas
    /// e sem dar nome ao que o fragmento é.
    /// </summary>
    [Fact]
    public void Act3_TextsPlantTheCultTheDeadAndTheCrown_WithoutAnswering()
    {
        var sign = Quest("o-sinal-nas-colinas").CompletionText;
        Assert.Contains("culto", sign, StringComparison.Ordinal);
        Assert.Contains("ainda não sei", sign, StringComparison.Ordinal);

        Assert.Contains("ninguém sabe", Quest("os-mortos-das-granjas").CompletionText, StringComparison.Ordinal);

        var herald = Quest("o-arauto-cinzento").CompletionText;
        Assert.Contains("marca da coroa", herald, StringComparison.Ordinal);
        Assert.Contains("Posto Ardun", herald, StringComparison.Ordinal);
        Assert.Contains("Bosque de Ysmer", herald, StringComparison.Ordinal);

        foreach (var id in Act.Select(a => a.Id))
        {
            var quest = Quest(id);
            foreach (var text in new[] { quest.OfferText, quest.ProgressText, quest.CompletionText })
            {
                Assert.DoesNotContain("Coroa Partida", text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("quem paga é", text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("é quem paga", text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    // Percurso do ato, sem rede

    /// <summary>
    /// Um personagem de cada classe que já concluiu os atos 1 e 2 aceita,
    /// cumpre e entrega as 4 missões em ordem, com os dados reais e as zonas
    /// reais da Vila, das Colinas, das Granjas e da Orla. No fim tem as 12
    /// principais concluídas, nenhuma ativa, nem sinal nem fragmento no
    /// inventário, e o set e a arma do nível 10 da classe.
    /// </summary>
    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void Act3_Walkthrough_EndsWithTheLevel10SetAndWeaponOfTheClass(string classId)
    {
        // Nível 25, com a cura do Irmão Doran antes de cada missão de combate:
        // sem regeneração entre os abates, no nível 15 (o do ato 2), mesmo com a
        // cura, o mago morre nos mortos das Granjas e o DK e o arqueiro morrem
        // no Arauto Cinzento (1 200 de vida, feito para grupo de 2 a 4). Com o
        // comportamento de chefe (tarefa 8.7: 4 Mortos das Granjas chamados e a
        // Chuva de Cinzas), no nível 20 o mago morre no Arauto. O 25 é o menor
        // nível, de 5 em 5, que passa nas 4 classes.
        var run = new QuestWalkthrough(classId, [Vila, Colinas, Granjas, Orla], new QuestLog(completed: Acts1And2), level: 25);

        // 9. O Sinal nas Colinas: a torre de vigia e o sinal do culto lá dentro.
        run.Choose(Mareth, "O Tobias reconheceu as marcas.");
        Assert.True(run.Log.IsActive("o-sinal-nas-colinas"));
        run.GoToColinas();
        run.WalkIntoLocal(Colinas, Tower);
        run.Gather(Sign);
        Assert.True(run.Log.TryGetProgress("o-sinal-nas-colinas", out var sign));
        Assert.Equal([1, 1], sign);
        run.GoToVila();
        run.Choose(Mareth, "Estive na torre de vigia.");

        // 10. Os Mortos das Granjas: 6 mortos e o cemitério.
        run.Choose(Mareth, "O que se ouve das Granjas Queimadas?");
        run.Heal();
        run.GoToGranjas();
        for (var i = 0; i < 6; i++)
        {
            run.Kill(Dead);
        }

        run.WalkIntoLocal(Granjas, Cemetery);
        Assert.True(run.Log.TryGetProgress("os-mortos-das-granjas", out var dead));
        Assert.Equal([6, 1], dead);
        run.GoToVila();
        run.Choose(Mareth, "Os mortos das Granjas não descansam.");

        // 11. O Rastro até a Mata: 6 acólitos e o santuário escondido.
        run.Choose(Mareth, "Para onde vai o rastro?");
        run.Heal();
        run.GoToOrla();
        for (var i = 0; i < 6; i++)
        {
            run.Kill(Acolyte);
        }

        run.WalkIntoLocal(Orla, Shrine);
        Assert.True(run.Log.TryGetProgress("o-rastro-ate-a-mata", out var trail));
        Assert.Equal([6, 1], trail);
        run.GoToVila();
        run.Choose(Mareth, "Achei o santuário na Orla da Mata.");

        // 12. O Arauto Cinzento: o chefe e o fragmento que cai dele.
        run.Choose(Mareth, "Quem guarda o santuário?");
        run.Heal();
        run.GoToOrla();
        Assert.Equal(0, run.Inventory.CountOf(Fragment));
        run.Kill(Herald);
        Assert.Equal(1, run.Inventory.CountOf(Fragment));
        Assert.True(run.Log.TryGetProgress("o-arauto-cinzento", out var herald));
        Assert.Equal([1, 1], herald);
        run.GoToVila();
        run.Choose(Mareth, "O Arauto Cinzento caiu. Ele guardava isto.");

        Assert.Equal(
            Acts1And2.Concat(Act.Select(a => a.Id)).Order(StringComparer.Ordinal),
            run.Log.CompletedIds.Order(StringComparer.Ordinal));
        Assert.Equal(0, run.Log.ActiveCount);
        Assert.Equal(0, run.Inventory.CountOf(Sign));
        Assert.Equal(0, run.Inventory.CountOf(Fragment));

        // As recompensas, na ordem das entregas; a última lista só os itens do
        // nível 10 da classe, que estão no inventário.
        Assert.Equal(Act.Select(a => (a.Id, a.Experience)), run.Rewards.Select(r => (r.QuestId, r.Experience)));
        Assert.All(run.Rewards.Take(3), r => Assert.Empty(r.Items));
        Assert.Equal(
            Level10Items[classId].Select(itemId => new QuestRewardItemData(itemId, 1, classId)),
            run.Rewards[^1].Items);
        Assert.All(Level10Items[classId], itemId => Assert.Equal(1, run.Inventory.CountOf(itemId)));
        Assert.All(
            Level10Items.Where(pair => pair.Key != classId).SelectMany(pair => pair.Value),
            itemId => Assert.Equal(0, run.Inventory.CountOf(itemId)));
    }
}
