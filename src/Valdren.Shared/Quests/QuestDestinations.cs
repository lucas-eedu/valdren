using Valdren.Shared.Data;
using Valdren.Shared.Navigation;
using Valdren.Shared.World;

namespace Valdren.Shared.Quests;

/// <summary>
/// Destino da caminhada automática para o objetivo atual de uma missão (ver
/// <c>docs/tecnico/caminhada-automatica.md</c>). Só lê as posições dos pontos
/// dos mapas e o progresso recebido do servidor; não calcula marcador nem
/// visibilidade. Função pura, sem Godot.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Todos os objetivos cumpridos: o NPC que recebe a entrega.</item>
/// <item>Senão, o primeiro objetivo incompleto, na ordem do arquivo:
/// <c>falar</c> vai ao NPC; <c>derrotar</c> e <c>chefe</c>, à área de
/// surgimento dos pontos <c>monstro</c> do monstro; <c>coletar</c>, aos
/// pontos <c>coleta</c> do item ou, sem nenhum, aos pontos <c>monstro</c> dos
/// monstros das quedas; <c>ir_ate</c>, ao ponto <c>local</c> com o raio de
/// chegada do servidor.</item>
/// <item>NPC: área de 1 tile em volta de cada ponto <c>npc</c> (PROVISÓRIO,
/// <see cref="NpcAreaRadius"/>); coleta: 1 tile em volta do ponto
/// (PROVISÓRIO, <see cref="GatherAreaRadius"/>).</item>
/// </list>
/// </remarks>
public static class QuestDestinations
{
    /// <summary>Raio da área de chegada em volta do ponto <c>npc</c>. PROVISÓRIO: 1 (para ao lado do NPC).</summary>
    public const int NpcAreaRadius = 1;

    /// <summary>Raio da área de chegada em volta do ponto <c>coleta</c>. PROVISÓRIO: 1 (para ao lado do item).</summary>
    public const int GatherAreaRadius = 1;

    /// <summary>O destino do objetivo atual da missão.</summary>
    /// <param name="quest">A missão (dos dados).</param>
    /// <param name="progress">Progresso recebido do servidor (valor ausente conta como 0).</param>
    /// <param name="data">Dados do jogo, para os nomes e as quedas.</param>
    /// <param name="zones">Mapas das zonas, por id.</param>
    /// <returns><c>null</c> se nenhum ponto do destino foi achado nos mapas.</returns>
    public static WalkDestination? For(
        QuestData quest,
        IReadOnlyList<int> progress,
        GameData data,
        IReadOnlyDictionary<string, ZoneMap> zones)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(zones);

        if (ClientQuestState.AllObjectivesDone(quest, progress))
        {
            return ToNpc(quest.ReceiverNpcId, data, zones);
        }

        for (var i = 0; i < quest.Objectives.Count; i++)
        {
            var objective = quest.Objectives[i];
            var value = i < progress.Count ? progress[i] : 0;
            if (value >= objective.Count)
            {
                continue;
            }

            return objective.Type switch
            {
                QuestObjectiveType.Talk => ToNpc(objective.NpcId, data, zones),
                QuestObjectiveType.Defeat or QuestObjectiveType.Boss => ToMonsters(
                    MonsterName(objective.MonsterId, data), [objective.MonsterId], zones),
                QuestObjectiveType.Collect => ToGather(objective, data, zones),
                QuestObjectiveType.GoTo => ToLocal(objective.LocalId, quest.Name, zones),
                _ => null,
            };
        }

        return null;
    }

    /// <summary>
    /// Igual a <see cref="For(QuestData, IReadOnlyList{int}, GameData, IReadOnlyDictionary{string, ZoneMap})"/>
    /// pelo id da missão; <c>null</c> para missão desconhecida nos dados.
    /// </summary>
    public static WalkDestination? For(
        string? questId,
        IReadOnlyList<int> progress,
        GameData data,
        IReadOnlyDictionary<string, ZoneMap> zones)
    {
        ArgumentNullException.ThrowIfNull(data);
        return data.TryGetQuest(questId, out var quest) ? For(quest, progress, data, zones) : null;
    }

    private static WalkDestination? ToNpc(string? npcId, GameData data, IReadOnlyDictionary<string, ZoneMap> zones)
    {
        if (npcId is null)
        {
            return null;
        }

        var areas = new Dictionary<string, IReadOnlyList<TileBounds>>(StringComparer.Ordinal);
        var tiles = new Dictionary<string, IReadOnlyList<(int X, int Y)>>(StringComparer.Ordinal);
        foreach (var (zoneId, map) in Ordered(zones))
        {
            var points = map.Points
                .Where(p => p is not null && p.Type == ZonePointType.Npc && string.Equals(p.Id, npcId, StringComparison.Ordinal))
                .ToArray();
            if (points.Length == 0)
            {
                continue;
            }

            areas[zoneId] = points.Select(p => TileBounds.Around(p.X, p.Y, NpcAreaRadius)).ToArray();
            tiles[zoneId] = points.Select(p => (p.X, p.Y)).ToArray();
        }

        if (areas.Count == 0)
        {
            return null;
        }

        var name = data.TryGetNpc(npcId, out var npc) ? npc.Name : npcId;
        return new WalkDestination(name, areas, npcId, tiles);
    }

    private static WalkDestination? ToMonsters(
        string displayName, IEnumerable<string?> monsterIds, IReadOnlyDictionary<string, ZoneMap> zones)
    {
        var ids = new HashSet<string>(monsterIds.OfType<string>(), StringComparer.Ordinal);
        if (ids.Count == 0)
        {
            return null;
        }

        var areas = new Dictionary<string, IReadOnlyList<TileBounds>>(StringComparer.Ordinal);
        foreach (var (zoneId, map) in Ordered(zones))
        {
            var found = map.Points
                .Where(p => p is not null && p.Type == ZonePointType.Monster && p.Id is not null && ids.Contains(p.Id))
                .Select(p => TileBounds.Around(p.X, p.Y, p.Radius))
                .ToArray();
            if (found.Length > 0)
            {
                areas[zoneId] = found;
            }
        }

        return areas.Count == 0 ? null : new WalkDestination(displayName, areas);
    }

    private static WalkDestination? ToGather(
        QuestObjectiveData objective, GameData data, IReadOnlyDictionary<string, ZoneMap> zones)
    {
        var name = objective.ItemId is not null && data.TryGetItem(objective.ItemId, out var item)
            ? item.Name
            : objective.ItemId ?? string.Empty;

        if (objective.ItemId is not null)
        {
            var areas = new Dictionary<string, IReadOnlyList<TileBounds>>(StringComparer.Ordinal);
            foreach (var (zoneId, map) in Ordered(zones))
            {
                var found = map.Points
                    .Where(p => p is not null && p.Type == ZonePointType.Gather
                        && string.Equals(p.Id, objective.ItemId, StringComparison.Ordinal))
                    .Select(p => TileBounds.Around(p.X, p.Y, GatherAreaRadius))
                    .ToArray();
                if (found.Length > 0)
                {
                    areas[zoneId] = found;
                }
            }

            if (areas.Count > 0)
            {
                return new WalkDestination(name, areas);
            }
        }

        return ToMonsters(name, objective.DropsOrEmpty.Select(d => d?.MonsterId), zones);
    }

    private static WalkDestination? ToLocal(string? localId, string questName, IReadOnlyDictionary<string, ZoneMap> zones)
    {
        if (localId is null)
        {
            return null;
        }

        var areas = new Dictionary<string, IReadOnlyList<TileBounds>>(StringComparer.Ordinal);
        foreach (var (zoneId, map) in Ordered(zones))
        {
            var found = map.Points
                .Where(p => p is not null && p.Type == ZonePointType.Local && string.Equals(p.Id, localId, StringComparison.Ordinal))
                .Select(p => TileBounds.Around(p.X, p.Y, p.Radius))
                .ToArray();
            if (found.Length > 0)
            {
                areas[zoneId] = found;
            }
        }

        return areas.Count == 0 ? null : new WalkDestination(questName, areas);
    }

    private static string MonsterName(string? monsterId, GameData data) =>
        monsterId is not null && data.TryGetMonster(monsterId, out var monster) ? monster.Name : monsterId ?? string.Empty;

    private static IEnumerable<(string ZoneId, ZoneMap Map)> Ordered(IReadOnlyDictionary<string, ZoneMap> zones) =>
        zones
            .Where(pair => pair.Key is not null && pair.Value is not null)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => (pair.Key, pair.Value));
}
