using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// As missões principais do ato 1, "Chegada" (tarefa 8.4a), com os dados de
/// <c>data/</c>: as 4 missões encadeadas da Capitã, os alvos nas zonas certas,
/// a recompensa por classe da última (o set do nível 5) e o percurso do ato
/// inteiro sem rede, nas zonas reais da Vila de Tharn e dos Pastos do Moinho.
/// Valores provisórios em <c>docs/design/2026-12-02-valores-provisorios-missoes-ato-1.md</c>.
/// </summary>
public class MainQuestsAct1Tests
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";
    private const string Mareth = "mareth-ivenn";
    private const string Doran = "irmao-doran";
    private const string Olna = "olna-ferreira";
    private const string Stone = "pedra-trabalhada";
    private const int Tick = 50;

    /// <summary>As 4 principais, na ordem do ato: quem dá, quem recebe, nível mínimo e experiência.</summary>
    private static readonly (string Id, string Giver, string Receiver, int MinLevel, long Experience)[] Act =
    [
        ("chegada-a-tharn", Mareth, Mareth, 1, 50),
        ("coelhos-dos-pastos", Mareth, Mareth, 1, 120),
        ("a-carroca-roubada", Mareth, Mareth, 2, 320),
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
    public void Act1_HasTheFourMainQuestsChainedInOrder()
    {
        var main = TestGameData.Real.Quests.Where(q => q.Category == QuestCategory.Main).ToArray();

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

        Assert.Equal(1090, Act.Sum(a => a.Experience));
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
    /// Vila; os monstros, o local e as pedras nos Pastos.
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
        Assert.All(Act.Take(3), a => Assert.Empty(Quest(a.Id).RewardsOrNone.Items));
    }

    // Percurso do ato, sem rede

    /// <summary>
    /// Um personagem de cada classe aceita, cumpre e entrega as 4 missões em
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
        var run = new Walkthrough(classId);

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

        // 3. A Carroça Roubada: 6 saqueadores e o local da carroça.
        run.Choose(Mareth, "O que houve com as carroças?");
        run.GoToPastos();
        for (var i = 0; i < 6; i++)
        {
            run.Kill("saqueador");
        }

        run.WalkIntoTheCartLocal();
        run.GoToVila();
        run.Choose(Mareth, "Achei a carroça.");

        // 4. Ferro e Pedra: 3 pedras trabalhadas junto da carroça, entregues à Olna.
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

    /// <summary>
    /// O personagem de teste e as duas zonas reais, com o mesmo relógio, a
    /// mesma rede de mentira e o mesmo alocador de ids (como no mundo).
    /// </summary>
    private sealed class Walkthrough
    {
        private const long Session = 1;
        private const string Name = "Ana";

        /// <summary>Nível do personagem de teste: alto o bastante para vencer os monstros dos Pastos sem morrer.</summary>
        private const int Level = 10;

        private readonly FakeClock _clock = new();
        private readonly RecordingSessionControl _sessions = new();
        private readonly Zone _vila;
        private readonly Zone _pastos;
        private Zone _current;

        public Walkthrough(string classId)
        {
            var ids = new EntityIdAllocator();
            _vila = Create(Vila, ids);
            _pastos = Create(Pastos, ids);

            Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
            var stats = StatCalculator.Compute(cls, Level);
            Inventory = new Valdren.Shared.Items.Inventory(TestGameData.Real);
            var combat = new PlayerCombatant(
                Level, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: Log, Inventory: Inventory);
            Assert.True(_vila.TryGetEntry(out var x, out var y));
            _vila.JoinAt(Session, Name, x, y, combat);
            _current = _vila;
        }

        public QuestLog Log { get; } = new();

        public Valdren.Shared.Items.Inventory Inventory { get; }

        public List<QuestReward> Rewards { get; } = [];

        private Zone Create(string zoneId, EntityIdAllocator ids)
        {
            var zone = Zone.FromMap(
                zoneId,
                Map(zoneId),
                _clock,
                _sessions,
                ids: ids,
                random: new FixedCombatRandom(10),
                gameData: TestGameData.Real,
                behaviorRandom: new FixedCombatRandom(0));
            _clock.Advance(TimeSpan.FromMilliseconds(Tick));
            zone.Step();
            return zone;
        }

        private T[] Sent<T>() => _sessions.SentTo(Session).OfType<T>().ToArray();

        private void Advance(int milliseconds = Tick)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
            _current.Step();
        }

        private ZoneEntityInfo Me()
        {
            Assert.True(_current.TryGetEntity(Session, out var info));
            return info;
        }

        /// <summary>Leva o personagem a um tile da zona dada (sai de uma e chega na outra, como na troca de zona).</summary>
        private void MoveTo(Zone zone, int x, int y)
        {
            Assert.True(_current.TryGetTransferState(Session, out var combat, out var lastCombatAt, out var skills));
            var entityId = Me().EntityId;
            _current.Leave(Session);
            zone.Arrive(Session, entityId, Name, x, y, inCombat: false, combat, lastCombatAt, skills);
            _current = zone;
            Assert.Same(Log, combat!.Quests);
            Assert.Same(Inventory, combat.Inventory);
        }

        /// <summary>Leva o personagem a um tile livre vizinho do tile dado.</summary>
        private void MoveNextTo(int x, int y)
        {
            foreach (var (dx, dy) in new[] { (0, 1), (1, 0), (-1, 0), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) })
            {
                if (_current.IsFreeTile(x + dx, y + dy))
                {
                    MoveTo(_current, x + dx, y + dy);
                    return;
                }
            }

            Assert.Fail($"Nenhum tile livre em volta de ({x}, {y}) em '{_current.ZoneId}'.");
        }

        /// <summary>Vai aos Pastos pela chegada da saída norte da Vila, no tile (79, 155).</summary>
        public void GoToPastos() => MoveTo(_pastos, 79, 155);

        public void GoToVila()
        {
            Assert.True(_vila.TryGetEntry(out var x, out var y));
            MoveTo(_vila, x, y);
        }

        private int NpcEntity(string npcId) =>
            _current.NpcEntityIds.Single(id => _current.TryGetNpcId(id, out var found) && found == npcId);

        /// <summary>Vai até o NPC e abre a conversa (é o que conta o <c>falar</c>).</summary>
        private int OpenDialog(string npcId)
        {
            var npc = NpcEntity(npcId);
            Assert.True(_current.TryGetEntityById(npc, out var info));
            MoveNextTo(info.X, info.Y);
            _current.Interact(Session, npc);
            Assert.True(_current.TryGetOpenDialog(Session, out _), $"Diálogo com '{npcId}' fechado.");
            return npc;
        }

        public void Talk(string npcId)
        {
            OpenDialog(npcId);
            Choose("Até logo.");
        }

        /// <summary>Abre o diálogo com o NPC e escolhe a escolha visível com o texto dado.</summary>
        public void Choose(string npcId, string text)
        {
            OpenDialog(npcId);
            Choose(text);
            Rewards.AddRange(_current.TakeQuestRewards());
        }

        private void Choose(string text)
        {
            var shown = Sent<DialogShown>()[^1];
            var index = Array.IndexOf(shown.Choices, text);
            Assert.True(index >= 0, $"A escolha '{text}' não está visível: {string.Join(" | ", shown.Choices)}");
            _current.ChooseDialogOption(Session, index);
            Assert.Empty(Sent<QuestRejected>());
        }

        /// <summary>
        /// Abate um monstro do tipo dado: fica ao lado dele (de novo, se ele
        /// sair de perto) e ataca até ele sumir da zona.
        /// </summary>
        public void Kill(string monsterId)
        {
            Advance(1000);
            var monster = _current.MonsterIds
                .Where(id => _current.TryGetMonster(id, out var info) && info.MonsterId == monsterId)
                .Order()
                .First();
            for (var i = 0; i < 4000 && _current.TryGetMonster(monster, out var info); i++)
            {
                var me = Me();
                Assert.True(me.CurrentHp > 0, $"O personagem morreu lutando contra '{monsterId}'.");
                if (Math.Max(Math.Abs(me.X - info.X), Math.Abs(me.Y - info.Y)) > 1)
                {
                    MoveNextTo(info.X, info.Y);
                }

                _current.SetTarget(Session, monster);
                Advance();
            }

            Assert.False(_current.TryGetMonster(monster, out _), $"'{monsterId}' não morreu.");
        }

        /// <summary>Chega a 4 tiles ao sul do local da carroça e anda para o norte até entrar no raio.</summary>
        public void WalkIntoTheCartLocal()
        {
            var local = Map(Pastos).Points.Single(p => p.Type == ZonePointType.Local && p.Id == "carroca-roubada");
            MoveTo(_pastos, local.X, local.Y + local.Radius + 1);
            Assert.Equal([6, 0], Assert.Single(Log.ActiveEntries()).Progress);

            _current.SetIntent(Session, Direction.North);
            for (var i = 0; i < 40 && Log.ActiveEntries().Single().Progress[1] == 0; i++)
            {
                Advance();
            }

            _current.SetIntent(Session, Direction.None);
            Advance();
            Assert.Equal([6, 1], Log.ActiveEntries().Single().Progress);
            Assert.InRange(Me().Y, local.Y, local.Y + local.Radius);
        }

        /// <summary>Vai até um ponto de coleta do item e pega.</summary>
        public void Gather(string itemId)
        {
            Assert.True(TestGameData.Real.TryGetItem(itemId, out var item));
            var before = Inventory.CountOf(itemId);
            var gatherable = _current.GatherableIds
                .Where(id => _current.TryGetEntityById(id, out var info) && info.Name == item.Name)
                .Order()
                .First();
            Assert.True(_current.TryGetEntityById(gatherable, out var target));
            MoveNextTo(target.X, target.Y);

            _current.Interact(Session, gatherable);

            Assert.Empty(Sent<GatherRejected>());
            Assert.Equal(before + 1, Inventory.CountOf(itemId));
        }
    }
}
