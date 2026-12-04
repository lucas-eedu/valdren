using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// As missões opcionais da região dos Campos de Tharn (tarefa 8.5): 12
/// secundárias, duas por zona, e 5 repetíveis do quadro de avisos, como manda
/// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c> (seção 5,
/// decidido), com os valores provisórios de
/// <c>docs/design/2026-12-02-valores-provisorios-missoes-secundarias.md</c>.
/// </summary>
public class RegionQuestsTests
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";
    private const string Vau = "vau-do-tharn";
    private const string Colinas = "colinas-do-vigia";
    private const string Granjas = "granjas-queimadas";
    private const string Orla = "orla-da-mata";

    private const string Tobias = "velho-tobias";
    private const string Doran = "irmao-doran";
    private const string Olna = "olna-ferreira";
    private const string Board = "quadro-de-avisos-tharn";

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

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

    /// <summary>As 12 secundárias: zona e quem dá (e recebe).</summary>
    private static readonly (string Id, string Zone, string Giver)[] SideQuests =
    [
        ("a-dobradica-de-tobias", Vila, Tobias),
        ("os-nomes-do-altar", Vila, Doran),
        ("erva-para-o-templo", Pastos, Doran),
        ("o-moinho-do-pai", Pastos, Tobias),
        ("a-ponte-do-tharn", Vau, Tobias),
        ("ferro-roubado", Vau, Olna),
        ("mordidas-de-lobo", Colinas, Doran),
        ("a-insignia-do-vigia", Colinas, Tobias),
        ("descanso-aos-mortos", Granjas, Doran),
        ("a-casa-da-granja-norte", Granjas, Tobias),
        ("paginas-do-culto", Orla, Doran),
        ("pedra-que-anda", Orla, Olna),
    ];

    /// <summary>As 5 repetíveis do quadro: zona e nível mínimo (um por faixa).</summary>
    private static readonly (string Id, string Zone, int MinLevel)[] RepeatableQuests =
    [
        ("javalis-nas-cercas", Pastos, 2),
        ("juncos-do-vau", Vau, 3),
        ("peles-para-o-inverno", Colinas, 5),
        ("espigas-das-granjas", Granjas, 6),
        ("acolitos-na-trilha", Orla, 8),
    ];

    /// <summary>Experiência provisória das 16 missões novas.</summary>
    private static readonly Dictionary<string, long> Experience = new(StringComparer.Ordinal)
    {
        ["a-dobradica-de-tobias"] = 40,
        ["os-nomes-do-altar"] = 40,
        ["erva-para-o-templo"] = 80,
        ["o-moinho-do-pai"] = 150,
        ["a-ponte-do-tharn"] = 150,
        ["ferro-roubado"] = 240,
        ["mordidas-de-lobo"] = 350,
        ["a-insignia-do-vigia"] = 480,
        ["descanso-aos-mortos"] = 480,
        ["a-casa-da-granja-norte"] = 630,
        ["paginas-do-culto"] = 800,
        ["pedra-que-anda"] = 990,
        ["juncos-do-vau"] = 110,
        ["peles-para-o-inverno"] = 260,
        ["espigas-das-granjas"] = 360,
        ["acolitos-na-trilha"] = 600,
    };

    private static readonly Lazy<Dictionary<string, ZoneMap>> Zones = new(() =>
        ZoneLevels.Keys.ToDictionary(z => z, z => TmjZoneReader.ReadFile(Path.Combine(ZonesDir, z + ".tmj")), StringComparer.Ordinal));

    private static QuestData Quest(string id)
    {
        Assert.True(TestGameData.Real.TryGetQuest(id, out var quest), $"Missão '{id}' fora de data/quests.json.");
        return quest;
    }

    [Fact]
    public void RealData_Loads()
    {
        var result = GameDataLoader.LoadDirectory(TestGameData.DataDir);

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
    }

    /// <summary>
    /// 12 secundárias, 5 repetíveis e as 12 principais dos atos 1 (tarefa 8.4a),
    /// 2 (tarefa 8.4b) e 3 (tarefa 8.4c), na ordem do arquivo.
    /// </summary>
    [Fact]
    public void Quests_HaveTwelveSideFiveRepeatable_AndTheTwelveMainOfTheThreeActs()
    {
        var quests = TestGameData.Real.Quests;

        Assert.Equal(
            SideQuests.Select(q => q.Id).Order(StringComparer.Ordinal),
            quests.Where(q => q.Category == QuestCategory.Side).Select(q => q.Id).Order(StringComparer.Ordinal));
        Assert.Equal(
            RepeatableQuests.Select(q => q.Id).Order(StringComparer.Ordinal),
            quests.Where(q => q.Category == QuestCategory.Repeatable).Select(q => q.Id).Order(StringComparer.Ordinal));
        Assert.Equal(
            [
                "chegada-a-tharn", "coelhos-dos-pastos", "a-carroca-roubada", "ferro-e-pedra",
                "olhos-sobre-o-vau", "o-acampamento-do-vau", "o-meio-nome", "as-marcas-da-carta",
                "o-sinal-nas-colinas", "os-mortos-das-granjas", "o-rastro-ate-a-mata", "o-arauto-cinzento",
            ],
            quests.Where(q => q.Category == QuestCategory.Main).Select(q => q.Id));
    }

    [Fact]
    public void SideQuests_TwoPerZone_WithTextsAndLevelInsideTheZoneRange()
    {
        Assert.All(
            ZoneLevels.Keys,
            zone => Assert.Equal(2, SideQuests.Count(q => q.Zone == zone)));

        Assert.All(SideQuests, entry =>
        {
            var quest = Quest(entry.Id);
            Assert.False(string.IsNullOrWhiteSpace(quest.OfferText), entry.Id);
            Assert.False(string.IsNullOrWhiteSpace(quest.ProgressText), entry.Id);
            Assert.False(string.IsNullOrWhiteSpace(quest.CompletionText), entry.Id);
            var (min, max) = ZoneLevels[entry.Zone];
            Assert.InRange(quest.MinLevel, min, max);
        });
    }

    [Fact]
    public void SideQuests_UseTalkDefeatCollectAndGoTo()
    {
        var types = SideQuests.SelectMany(q => Quest(q.Id).Objectives).Select(o => o.Type).Distinct().ToHashSet();

        Assert.Contains(QuestObjectiveType.Talk, types);
        Assert.Contains(QuestObjectiveType.Defeat, types);
        Assert.Contains(QuestObjectiveType.Collect, types);
        Assert.Contains(QuestObjectiveType.GoTo, types);
        Assert.DoesNotContain(QuestObjectiveType.Boss, types);
    }

    /// <summary>
    /// O alvo de cada objetivo está na zona da missão: ponto <c>monstro</c> do
    /// monstro de <c>derrotar</c> ou de algum monstro das quedas, ponto
    /// <c>coleta</c> do item de <c>coletar</c> sem quedas, ponto <c>local</c>
    /// do <c>ir_ate</c> e ponto <c>npc</c> do <c>falar</c>.
    /// </summary>
    [Fact]
    public void EveryObjective_HasItsTargetInTheQuestZone()
    {
        var entries = SideQuests.Select(q => (q.Id, q.Zone)).Concat(RepeatableQuests.Select(q => (q.Id, q.Zone)));

        foreach (var (id, zone) in entries)
        {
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

    [Fact]
    public void SideAndRepeatable_HaveNoRequiredQuests_AndNoMainRequiresThem()
    {
        var optional = TestGameData.Real.Quests.Where(q => q.Category != QuestCategory.Main).ToArray();
        var optionalIds = optional.Select(q => q.Id).ToHashSet(StringComparer.Ordinal);

        Assert.All(optional, q => Assert.Empty(q.RequiredQuests));
        Assert.All(
            TestGameData.Real.Quests.Where(q => q.Category == QuestCategory.Main),
            q => Assert.DoesNotContain(q.RequiredQuests, optionalIds.Contains));
    }

    [Fact]
    public void NewQuests_RewardOnlyTheProvisionalExperience()
    {
        Assert.Equal(16, Experience.Count);
        Assert.All(Experience, pair =>
        {
            var rewards = Quest(pair.Key).RewardsOrNone;
            Assert.Equal(pair.Value, rewards.Experience);
            Assert.True(rewards.Experience > 0, pair.Key);
            Assert.Empty(rewards.Items);
        });

        // Nenhuma secundária ou repetível dá equipamento.
        Assert.All(
            TestGameData.Real.Quests.Where(q => q.Category != QuestCategory.Main).SelectMany(q => q.RewardsOrNone.Items),
            i => Assert.True(
                TestGameData.Real.TryGetItem(i.ItemId, out var item) && item.Type != ItemType.Equipment,
                $"Equipamento '{i.ItemId}' em recompensa de missão opcional."));
    }

    [Fact]
    public void SideQuests_AreGivenAndReceivedByTobiasDoranAndOlna()
    {
        Assert.All(SideQuests, entry =>
        {
            var quest = Quest(entry.Id);
            Assert.Equal(entry.Giver, quest.GiverNpcId);
            Assert.Equal(entry.Giver, quest.ReceiverNpcId);
        });

        Assert.Equal(5, SideQuests.Count(q => q.Giver == Tobias));
        Assert.Equal(5, SideQuests.Count(q => q.Giver == Doran));
        Assert.Equal(2, SideQuests.Count(q => q.Giver == Olna));
    }

    [Fact]
    public void Repeatables_AreFromTheBoard_OnePerRange_HuntOrGather()
    {
        Assert.All(RepeatableQuests, entry =>
        {
            var quest = Quest(entry.Id);
            Assert.Equal(Board, quest.GiverNpcId);
            Assert.Equal(Board, quest.ReceiverNpcId);
            Assert.Equal(entry.MinLevel, quest.MinLevel);
            var (min, max) = ZoneLevels[entry.Zone];
            Assert.InRange(quest.MinLevel, min, max);
            Assert.All(
                quest.Objectives,
                o => Assert.Contains(o.Type, new[] { QuestObjectiveType.Defeat, QuestObjectiveType.Collect }));
        });
    }

    /// <summary>A escolha de aceitar e a de entregar de cada missão nova ficam no nó inicial de quem dá.</summary>
    [Fact]
    public void NewQuests_HaveAcceptAndDeliverInTheGiverStartNode()
    {
        foreach (var id in Experience.Keys)
        {
            var quest = Quest(id);
            Assert.True(TestGameData.Real.TryGetNpc(quest.GiverNpcId, out var npc), quest.GiverNpcId);
            Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var start), npc.DialogId);

            Assert.Single(start.Choices, c => c.ActionId == DialogActionIds.AcceptQuest && c.QuestId == id);
            Assert.Single(start.Choices, c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
            Assert.Equal(DialogActionIds.Close, start.Choices[^1].ActionId);
        }
    }

    /// <summary>
    /// Cada item de <c>coletar</c> aparece numa só missão real, salvo o
    /// encadeamento da carta de Brask (#131: a <c>o-meio-nome</c> a dá de
    /// recompensa e a <c>as-marcas-da-carta</c>, que exige a anterior, a
    /// coleta de novo), e todo ponto <c>coleta</c> das zonas é de um item
    /// coletado por alguma missão real.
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
        Assert.True(TestGameData.Real.TryGetQuest("o-meio-nome", out var first));
        Assert.True(TestGameData.Real.TryGetQuest("as-marcas-da-carta", out var second));
        Assert.Equal(["o-meio-nome"], second.RequiredQuests);
        Assert.False(first.IsRepeatable);
        Assert.Contains(first.RewardsOrNone.Items, i => i.ItemId == letter.Key && i.ClassId is null);
        Assert.All(collected, c =>
        {
            Assert.True(TestGameData.Real.TryGetItem(c.Item, out var item), c.Item);
            Assert.Equal(ItemType.Quest, item.Type);
            Assert.NotEqual("pedra-com-marca", c.Item);
            Assert.NotEqual("carta-do-comprador", c.Item);
        });

        var items = collected.Select(c => c.Item).ToHashSet(StringComparer.Ordinal);
        foreach (var (zone, map) in Zones.Value)
        {
            Assert.All(
                map.Points.Where(p => p.Type == ZonePointType.Gather),
                p => Assert.True(items.Contains(p.Id!), $"Ponto de coleta '{p.Id}' em '{zone}' sem missão."));
        }
    }

    /// <summary>
    /// A Vila não tem ponto <c>local</c> nem <c>coleta</c>; a Orla ganhou o
    /// <c>local</c> do santuário no ato 3 (tarefa 8.4c) e continua sem ponto
    /// <c>coleta</c>.
    /// </summary>
    [Fact]
    public void Vila_HasNoLocalNorGatherPoint_AndOrlaHasNoGatherPoint()
    {
        Assert.DoesNotContain(Zones.Value[Vila].Points, p => p.Type is ZonePointType.Local or ZonePointType.Gather);
        Assert.DoesNotContain(Zones.Value[Orla].Points, p => p.Type == ZonePointType.Gather);
    }
}
