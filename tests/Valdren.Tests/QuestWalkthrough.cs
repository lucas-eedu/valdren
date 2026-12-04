using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Percurso de missões sem rede, para os testes dos atos da história: um
/// personagem de teste nas zonas reais dadas, com o mesmo relógio, a mesma
/// rede de mentira e o mesmo alocador de ids (como no mundo), e o mesmo
/// <see cref="QuestLog"/> e o mesmo <see cref="Valdren.Shared.Items.Inventory"/>
/// em todas, como na troca de zona. O personagem começa na chegada da Vila de Tharn.
/// </summary>
internal sealed class QuestWalkthrough
{
    public const string Vila = "vila-de-tharn";
    public const string Pastos = "pastos-do-moinho";
    public const string Vau = "vau-do-tharn";
    public const string Colinas = "colinas-do-vigia";
    public const string Granjas = "granjas-queimadas";
    public const string Orla = "orla-da-mata";

    /// <summary>Passos padrão de <see cref="Kill"/> (50 ms cada) até o monstro cair.</summary>
    public const int DefaultKillSteps = 4000;

    private const long Session = 1;
    private const string Name = "Ana";
    private const int Tick = 50;

    /// <summary>Nível padrão do personagem de teste: alto o bastante para vencer os monstros dos Pastos sem morrer.</summary>
    public const int DefaultLevel = 10;

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly Dictionary<string, Zone> _zones = new(StringComparer.Ordinal);
    private Zone _current;

    /// <param name="classId">Classe do personagem de teste.</param>
    /// <param name="zoneIds">As zonas reais que o percurso usa (a Vila sempre entra).</param>
    /// <param name="log">Missões do personagem no começo (por exemplo, as já concluídas); vazio se nulo.</param>
    /// <param name="level">
    /// Nível do personagem de teste (sem regeneração entre os abates, ele tem
    /// de aguentar todos os da missão com a vida cheia do começo).
    /// </param>
    public QuestWalkthrough(string classId, IEnumerable<string> zoneIds, QuestLog? log = null, int level = DefaultLevel)
    {
        Log = log ?? new QuestLog();

        var ids = new EntityIdAllocator();
        foreach (var zoneId in zoneIds.Prepend(Vila).Distinct(StringComparer.Ordinal))
        {
            _zones[zoneId] = Create(zoneId, ids);
        }

        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, level);
        Inventory = new Valdren.Shared.Items.Inventory(TestGameData.Real);
        var combat = new PlayerCombatant(
            level, stats, Vitals.FromStats(stats), cls.BasicAttack, cls.Id, Quests: Log, Inventory: Inventory);
        var vila = _zones[Vila];
        Assert.True(vila.TryGetEntry(out var x, out var y));
        vila.JoinAt(Session, Name, x, y, combat);
        _current = vila;
    }

    public QuestLog Log { get; }

    public Valdren.Shared.Items.Inventory Inventory { get; }

    public List<QuestReward> Rewards { get; } = [];

    public static ZoneMap Map(string zoneId) => TmjZoneReader.ReadFile(Path.Combine(ZonesDir, zoneId + ".tmj"));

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

    private Zone ZoneOf(string zoneId)
    {
        Assert.True(_zones.TryGetValue(zoneId, out var zone), $"Zona '{zoneId}' fora do percurso.");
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

    /// <summary>Vai aos Pastos (gerador v2, 96×96, desde a #147) pela chegada da saída norte da Vila, no tile (47, 91).</summary>
    public void GoToPastos() => MoveTo(ZoneOf(Pastos), 47, 91);

    /// <summary>Vai ao Vau (gerador v2, 96×96, desde a #148) pela chegada da saída norte dos Pastos, no tile (63, 91).</summary>
    public void GoToVau() => MoveTo(ZoneOf(Vau), 63, 91);

    /// <summary>Vai às Colinas (gerador v2, 96×96, desde a #149) pela chegada da saída do Vau para as Colinas (no noroeste dele), no tile (87, 91).</summary>
    public void GoToColinas() => MoveTo(ZoneOf(Colinas), 87, 91);

    /// <summary>
    /// Vai às Granjas (gerador v2, 96×96, desde a #150) pela chegada da saída do
    /// Vau para as Granjas (no nordeste dele), lida do destino dessa saída no
    /// <c>.tmj</c> do Vau.
    /// </summary>
    public void GoToGranjas()
    {
        var exit = Assert.Single(Map(Vau).Exits, e => e.DestinationZone == Granjas);
        MoveTo(ZoneOf(Granjas), exit.DestinationX, exit.DestinationY);
    }

    /// <summary>Vai à Orla (gerador v2, 96×96, desde a #151) pela chegada da saída norte das Colinas, no tile (15, 91).</summary>
    public void GoToOrla() => MoveTo(ZoneOf(Orla), 15, 91);

    public void GoToVila()
    {
        var vila = ZoneOf(Vila);
        Assert.True(vila.TryGetEntry(out var x, out var y));
        MoveTo(vila, x, y);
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

    /// <summary>
    /// Na Vila, espera o estado em combate passar e pede ao Irmão Doran que
    /// cuide dos ferimentos (ação <c>curar</c>): vida e mana cheias.
    /// </summary>
    public void Heal()
    {
        Assert.Equal(Vila, _current.ZoneId);
        Advance(ZoneOptions.DefaultCombatTimeoutMs + 1000);
        OpenDialog("irmao-doran");
        Choose("Cuide dos meus ferimentos.");
        Advance();
        var me = Me();
        Assert.Equal(me.MaxHp, me.CurrentHp);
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
    /// sair de perto) e ataca até ele sumir da zona, em até
    /// <see cref="DefaultKillSteps"/> passos.
    /// </summary>
    public void Kill(string monsterId)
    {
        Advance(1000);
        var monster = _current.MonsterIds
            .Where(id => _current.TryGetMonster(id, out var info) && info.MonsterId == monsterId)
            .Order()
            .First();
        for (var i = 0; i < DefaultKillSteps &&_current.TryGetMonster(monster, out var info); i++)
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

    /// <summary>
    /// Chega a <c>raio + 1</c> tiles ao sul do ponto <c>local</c> da zona e
    /// anda para o norte até o objetivo <c>ir_ate</c> dele completar (a única
    /// missão ativa com esse objetivo).
    /// </summary>
    public void WalkIntoLocal(string zoneId, string localId)
    {
        var zone = ZoneOf(zoneId);
        var local = Map(zoneId).Points.Single(p => p.Type == ZonePointType.Local && p.Id == localId);
        var (questId, index) = Log.ActiveEntries()
            .SelectMany(entry =>
            {
                Assert.True(TestGameData.Real.TryGetQuest(entry.QuestId, out var quest), entry.QuestId);
                return quest.Objectives
                    .Select((objective, i) => (objective, i))
                    .Where(pair => pair.objective.Type == QuestObjectiveType.GoTo && pair.objective.LocalId == localId)
                    .Select(pair => (entry.QuestId, pair.i));
            })
            .Single();

        int Progress()
        {
            Assert.True(Log.TryGetProgress(questId, out var progress), questId);
            return progress[index];
        }

        MoveTo(zone, local.X, local.Y + local.Radius + 1);
        Assert.Equal(0, Progress());

        _current.SetIntent(Session, Direction.North);
        for (var i = 0; i < 40 && Progress() == 0; i++)
        {
            Advance();
        }

        _current.SetIntent(Session, Direction.None);
        Advance();
        Assert.Equal(1, Progress());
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

    /// <summary>Abandona a missão ativa (ação do diário, sem diálogo).</summary>
    public void Abandon(string questId)
    {
        _current.AbandonQuest(Session, questId);
        Assert.Empty(Sent<QuestRejected>());
        Assert.False(Log.IsActive(questId));
    }
}
