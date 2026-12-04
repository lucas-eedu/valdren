using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A cadeia única de missões dos Campos de Tharn (#222): o jogo tem só a linha
/// principal (decidido pelo Lucas em 2026-12-03), com as secundárias e
/// repetíveis que ficaram incorporadas como etapas e as outras removidas
/// (decidido por delegação, 2026-12-03, a revisar). Valores provisórios em
/// <c>docs/design/2026-12-03-valores-provisorios-cadeia-principal.md</c>.
/// </summary>
public class MainQuestChainTests
{
    private const string Vila = QuestWalkthrough.Vila;
    private const string Pastos = QuestWalkthrough.Pastos;
    private const string Vau = QuestWalkthrough.Vau;
    private const string Colinas = QuestWalkthrough.Colinas;
    private const string Granjas = QuestWalkthrough.Granjas;
    private const string Orla = QuestWalkthrough.Orla;

    private const string Mareth = "mareth-ivenn";
    private const string Tobias = "velho-tobias";
    private const string Doran = "irmao-doran";
    private const string Olna = "olna-ferreira";
    private const string Board = "quadro-de-avisos-tharn";

    /// <summary>
    /// As 19 missões, na ordem da cadeia: quem dá, quem recebe, zona, nível
    /// mínimo, experiência e o nível depois da entrega (só com missões).
    /// </summary>
    private static readonly (string Id, string Giver, string Receiver, string Zone, int MinLevel, long Experience, int LevelAfter)[] Chain =
    [
        ("chegada-a-tharn", Mareth, Mareth, Vila, 1, 100, 1),
        ("coelhos-dos-pastos", Mareth, Mareth, Pastos, 1, 150, 2),
        ("erva-para-o-templo", Doran, Doran, Pastos, 2, 200, 2),
        ("a-carroca-roubada", Mareth, Mareth, Pastos, 2, 350, 3),
        ("ferro-e-pedra", Mareth, Olna, Pastos, 3, 600, 4),
        ("olhos-sobre-o-vau", Mareth, Mareth, Vau, 4, 500, 4),
        ("juncos-do-vau", Doran, Doran, Vau, 4, 600, 5),
        ("ferro-roubado", Olna, Olna, Vau, 5, 800, 5),
        ("o-acampamento-do-vau", Mareth, Mareth, Vau, 5, 1000, 6),
        ("o-meio-nome", Mareth, Mareth, Vau, 5, 1400, 6),
        ("as-marcas-da-carta", Mareth, Tobias, Vila, 5, 950, 7),
        ("a-insignia-do-vigia", Tobias, Tobias, Colinas, 6, 1000, 7),
        ("o-sinal-nas-colinas", Mareth, Mareth, Colinas, 7, 1150, 7),
        ("espigas-das-granjas", Mareth, Mareth, Granjas, 7, 1000, 8),
        ("a-casa-da-granja-norte", Tobias, Tobias, Granjas, 7, 1200, 8),
        ("os-mortos-das-granjas", Mareth, Mareth, Granjas, 7, 1400, 8),
        ("o-rastro-ate-a-mata", Mareth, Mareth, Orla, 8, 1400, 9),
        ("pedra-que-anda", Olna, Olna, Orla, 9, 1700, 9),
        ("o-arauto-cinzento", Mareth, Mareth, Orla, 9, 3250, 10),
    ];

    /// <summary>As secundárias e repetíveis que viraram etapas da cadeia.</summary>
    private static readonly string[] Incorporated =
    [
        "erva-para-o-templo", "juncos-do-vau", "ferro-roubado", "a-insignia-do-vigia",
        "espigas-das-granjas", "a-casa-da-granja-norte", "pedra-que-anda",
    ];

    /// <summary>As 10 missões que saíram, e os 2 itens que ficaram órfãos.</summary>
    private static readonly string[] Removed =
    [
        "a-dobradica-de-tobias", "os-nomes-do-altar", "o-moinho-do-pai", "a-ponte-do-tharn", "mordidas-de-lobo",
        "descanso-aos-mortos", "paginas-do-culto", "javalis-nas-cercas", "peles-para-o-inverno", "acolitos-na-trilha",
        "pele-de-lobo", "pagina-do-culto",
    ];

    /// <summary>Como o texto de conclusão chama cada NPC que dá a próxima missão.</summary>
    private static readonly Dictionary<string, string> NpcCall = new(StringComparer.Ordinal)
    {
        [Mareth] = "Capitã",
        [Doran] = "Doran",
        [Olna] = "Olna",
        [Tobias] = "Tobias",
    };

    /// <summary>Faixa de nível de cada zona (tabela de zonas do documento da região).</summary>
    private static readonly Dictionary<string, (int Min, int Max)> ZoneLevels = new(StringComparer.Ordinal)
    {
        [Vila] = (1, 1),
        [Pastos] = (1, 3),
        [Vau] = (3, 5),
        [Colinas] = (5, 7),
        [Granjas] = (6, 8),
        [Orla] = (8, 10),
    };

    private static readonly Lazy<Dictionary<string, ZoneMap>> Zones = new(() =>
        ZoneLevels.Keys.ToDictionary(z => z, QuestWalkthrough.Map, StringComparer.Ordinal));

    private static QuestData Quest(string id)
    {
        Assert.True(TestGameData.Real.TryGetQuest(id, out var quest), $"Missão '{id}' fora de data/quests.json.");
        return quest;
    }

    private static DialogNodeData StartOf(string npcId)
    {
        Assert.True(TestGameData.Real.TryGetNpc(npcId, out var npc), npcId);
        Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var start), npc.DialogId);
        return start;
    }

    [Fact]
    public void RealData_Loads()
    {
        var result = GameDataLoader.LoadDirectory(TestGameData.DataDir);

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void Quests_AreTheNineteenOfTheChain_InOrder_AllMain()
    {
        var quests = TestGameData.Real.Quests;

        Assert.Equal(Chain.Select(c => c.Id), quests.Select(q => q.Id));
        Assert.All(quests, q => Assert.Equal(QuestCategory.Main, q.Category));
        Assert.All(quests, q => Assert.False(q.IsRepeatable, q.Id));
    }

    [Fact]
    public void Chain_IsLinear_EachRequiresThePrevious()
    {
        var quests = TestGameData.Real.Quests;

        Assert.Empty(quests[0].RequiredQuests);
        for (var i = 1; i < quests.Count; i++)
        {
            Assert.Equal([quests[i - 1].Id], quests[i].RequiredQuests);
        }

        Assert.All(
            quests,
            q => Assert.True(quests.Count(other => other.RequiredQuests.Contains(q.Id)) <= 1, q.Id));
    }

    [Fact]
    public void Chain_GiversReceiversTextsAndProvisionalValues()
    {
        foreach (var (id, giver, receiver, _, minLevel, experience, _) in Chain)
        {
            var quest = Quest(id);
            Assert.False(string.IsNullOrWhiteSpace(quest.Name), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.OfferText), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.ProgressText), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.CompletionText), id);
            Assert.Equal((giver, receiver), (quest.GiverNpcId, quest.ReceiverNpcId));
            Assert.Equal(minLevel, quest.MinLevel);
            Assert.Equal(experience, quest.RewardsOrNone.Experience);
        }

        Assert.Equal(18750, Chain.Sum(c => c.Experience));
    }

    /// <summary>
    /// Quando quem recebe uma missão não é quem dá a próxima, o texto de
    /// conclusão manda o jogador ao NPC da próxima.
    /// </summary>
    [Fact]
    public void CompletionText_PointsToTheNextGiver_WhenItChanges()
    {
        for (var i = 0; i + 1 < Chain.Length; i++)
        {
            var (id, _, receiver, _, _, _, _) = Chain[i];
            var nextGiver = Chain[i + 1].Giver;
            if (receiver == nextGiver)
            {
                continue;
            }

            Assert.Contains(NpcCall[nextGiver], Quest(id).CompletionText, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Só com as recompensas das missões, na ordem, com a curva real de
    /// <c>data/levels.json</c>: cada missão é aceita com o nível mínimo já
    /// alcançado, e a entrega do Arauto Cinzento leva ao nível 10.
    /// </summary>
    [Fact]
    public void Progression_OnlyQuestRewards_ReachEachMinLevelAndLevel10AtTheHerald()
    {
        var data = TestGameData.Real;
        var level = 1;
        long experience = 0;

        foreach (var (id, _, _, _, _, _, levelAfter) in Chain)
        {
            var quest = Quest(id);
            Assert.True(level >= quest.MinLevel, $"{id}: nível {level} abaixo do mínimo {quest.MinLevel}.");

            experience += quest.RewardsOrNone.Experience;
            while (data.ExperienceToNext(level) > 0 && experience >= data.ExperienceToNext(level))
            {
                experience -= data.ExperienceToNext(level);
                level++;
            }

            Assert.Equal(levelAfter, level);
        }

        Assert.Equal(10, level);
        Assert.Equal(0, experience);
    }

    [Fact]
    public void IncorporatedQuests_MinLevelInsideTheZoneRange()
    {
        Assert.Equal(7, Incorporated.Length);
        foreach (var id in Incorporated)
        {
            var entry = Assert.Single(Chain, c => c.Id == id);
            var (min, max) = ZoneLevels[entry.Zone];
            Assert.InRange(Quest(id).MinLevel, min, max);
        }
    }

    /// <summary>
    /// O alvo de cada objetivo das missões incorporadas está na zona dela:
    /// ponto <c>monstro</c> do monstro de <c>derrotar</c> ou de algum monstro
    /// das quedas, ponto <c>coleta</c> do item de <c>coletar</c> sem quedas,
    /// ponto <c>local</c> do <c>ir_ate</c> e ponto <c>npc</c> do <c>falar</c>.
    /// </summary>
    [Fact]
    public void EveryObjective_HasItsTargetInTheQuestZone()
    {
        foreach (var id in Incorporated)
        {
            var zone = Assert.Single(Chain, c => c.Id == id).Zone;
            var points = Zones.Value[zone].Points;
            bool Has(ZonePointType type, string? target) => points.Any(p => p.Type == type && p.Id == target);

            foreach (var objective in Quest(id).Objectives)
            {
                var found = objective.Type switch
                {
                    QuestObjectiveType.Talk => Has(ZonePointType.Npc, objective.NpcId),
                    QuestObjectiveType.Defeat => Has(ZonePointType.Monster, objective.MonsterId),
                    QuestObjectiveType.Collect when objective.DropsOrEmpty.Count > 0 =>
                        objective.DropsOrEmpty.Any(d => Has(ZonePointType.Monster, d.MonsterId)),
                    QuestObjectiveType.Collect => Has(ZonePointType.Gather, objective.ItemId),
                    QuestObjectiveType.GoTo => Has(ZonePointType.Local, objective.LocalId),
                    _ => false,
                };
                Assert.True(found, $"{id}: o alvo do objetivo {objective.Type} não está em '{zone}'.");
            }
        }
    }

    /// <summary>
    /// Aceitar fica no nó inicial de quem dá; entregar, no de quem recebe, com
    /// um só entregar por missão em todos os diálogos; a escolha de fechar
    /// continua a última de cada nó inicial.
    /// </summary>
    [Fact]
    public void Dialogs_AcceptInTheGiverStart_DeliverInTheReceiverStart()
    {
        foreach (var (id, giver, receiver, _, _, _, _) in Chain)
        {
            Assert.Single(StartOf(giver).Choices, c => c.ActionId == DialogActionIds.AcceptQuest && c.QuestId == id);
            Assert.Single(StartOf(receiver).Choices, c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
            Assert.Single(
                TestGameData.Real.Dialogs.SelectMany(d => d.Choices),
                c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
        }

        foreach (var npc in TestGameData.Real.Npcs)
        {
            Assert.Equal(DialogActionIds.Close, StartOf(npc.Id).Choices[^1].ActionId);
        }
    }

    /// <summary>O quadro de avisos fica no mapa, desativado: nenhuma escolha de missão.</summary>
    [Fact]
    public void NoticeBoard_StaysWithoutQuestChoices()
    {
        Assert.True(TestGameData.Real.TryGetNpc(Board, out var board));
        Assert.Equal(NpcKind.NoticeBoard, board.Kind);
        Assert.Contains(QuestWalkthrough.Map(Vila).Points, p => p.Type == ZonePointType.Npc && p.Id == Board);

        Assert.DoesNotContain(
            StartOf(Board).Choices,
            c => c.ActionId is DialogActionIds.AcceptQuest or DialogActionIds.DeliverQuest);
    }

    /// <summary>
    /// Nenhum id das missões removidas nem dos itens órfãos aparece em
    /// <c>data/quests.json</c>, <c>data/dialogs.json</c> e <c>data/items.json</c>.
    /// </summary>
    [Theory]
    [InlineData("quests.json")]
    [InlineData("dialogs.json")]
    [InlineData("items.json")]
    public void RemovedIds_AreGoneFromTheData(string file)
    {
        var text = File.ReadAllText(Path.Combine(TestGameData.DataDir, file));

        Assert.All(Removed, id => Assert.DoesNotContain($"\"{id}\"", text, StringComparison.Ordinal));
        Assert.All(Removed, id => Assert.False(TestGameData.Real.TryGetQuest(id, out _), id));
        Assert.All(Removed, id => Assert.False(TestGameData.Real.TryGetItem(id, out _), id));
    }

    /// <summary>
    /// Todo item de missão é coletado ou dado por alguma missão da cadeia,
    /// menos os dois itens de exemplo do inventário (<c>pedra-com-marca</c> e
    /// <c>carta-do-comprador</c>, de antes das missões), que nenhuma missão usa.
    /// </summary>
    [Fact]
    public void QuestItems_AreAllUsedByTheChain()
    {
        string[] examples = ["pedra-com-marca", "carta-do-comprador"];
        var used = TestGameData.Real.Quests
            .SelectMany(q => q.Objectives.Where(o => o.Type == QuestObjectiveType.Collect).Select(o => o.ItemId!)
                .Concat(q.RewardsOrNone.Items.Select(i => i.ItemId)))
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(
            TestGameData.Real.Items.Where(i => i.Type == ItemType.Quest && !examples.Contains(i.Id)),
            i => Assert.True(used.Contains(i.Id), $"Item de missão '{i.Id}' sem missão."));
        Assert.All(examples, id => Assert.DoesNotContain(id, used));
    }

    /// <summary>
    /// Cada item de <c>coletar</c> aparece numa só missão, salvo o
    /// encadeamento da carta de Brask (#131: a <c>o-meio-nome</c> a dá de
    /// recompensa e a <c>as-marcas-da-carta</c>, que exige a anterior, a
    /// coleta de novo), e todo ponto <c>coleta</c> das zonas é de um item
    /// coletado por alguma missão da cadeia.
    /// </summary>
    [Fact]
    public void CollectItems_AreUsedByOneQuest_AndEveryGatherPointServesOne()
    {
        var collected = TestGameData.Real.Quests
            .SelectMany(q => q.Objectives.Where(o => o.Type == QuestObjectiveType.Collect).Select(o => (Quest: q.Id, Item: o.ItemId!)))
            .ToArray();

        var shared = collected.GroupBy(c => c.Item).Where(g => g.Select(c => c.Quest).Distinct().Count() > 1).ToArray();
        var letter = Assert.Single(shared);
        Assert.Equal("carta-de-brask", letter.Key);
        Assert.Equal(["o-meio-nome", "as-marcas-da-carta"], letter.Select(c => c.Quest));
        Assert.Equal(["o-meio-nome"], Quest("as-marcas-da-carta").RequiredQuests);
        Assert.Contains(Quest("o-meio-nome").RewardsOrNone.Items, i => i.ItemId == letter.Key && i.ClassId is null);
        Assert.All(collected, c =>
        {
            Assert.True(TestGameData.Real.TryGetItem(c.Item, out var item), c.Item);
            Assert.Equal(ItemType.Quest, item.Type);
        });

        var items = collected.Select(c => c.Item).ToHashSet(StringComparer.Ordinal);
        foreach (var (zone, map) in Zones.Value)
        {
            Assert.All(
                map.Points.Where(p => p.Type == ZonePointType.Gather),
                p => Assert.True(items.Contains(p.Id!), $"Ponto de coleta '{p.Id}' em '{zone}' sem missão."));
        }
    }

    /// <summary>As missões incorporadas não dão equipamento: os sets continuam na ferro-e-pedra e no Arauto.</summary>
    [Fact]
    public void IncorporatedQuests_GiveOnlyExperience()
    {
        Assert.All(Incorporated, id => Assert.Empty(Quest(id).RewardsOrNone.Items));
    }

    /// <summary>
    /// A Vila não tem ponto <c>local</c> nem <c>coleta</c>; a Orla tem o
    /// <c>local</c> do santuário e nenhum ponto <c>coleta</c>.
    /// </summary>
    [Fact]
    public void Vila_HasNoLocalNorGatherPoint_AndOrlaHasNoGatherPoint()
    {
        Assert.DoesNotContain(Zones.Value[Vila].Points, p => p.Type is ZonePointType.Local or ZonePointType.Gather);
        Assert.DoesNotContain(Zones.Value[Orla].Points, p => p.Type == ZonePointType.Gather);
    }
}
