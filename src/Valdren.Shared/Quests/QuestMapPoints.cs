using Valdren.Shared.World;

namespace Valdren.Shared.Quests;

/// <summary>
/// Escolha dos pontos <c>local</c> que o minimapa desenha (ver
/// <c>docs/tecnico/interface-de-missoes.md</c>): os da zona atual cujo id é de
/// um objetivo <c>ir_ate</c> ativo e incompleto
/// (<see cref="ClientQuestState.ActiveGoToLocalIds"/>). Função pura, sem Godot.
/// </summary>
public static class QuestMapPoints
{
    /// <summary>Os pontos do tipo <see cref="ZonePointType.Local"/> cujo id está nos ativos, na ordem da zona.</summary>
    /// <param name="zonePoints">Pontos da zona atual; nulo é nenhum.</param>
    /// <param name="activeLocalIds">Ids de <c>local</c> ativos; nulo é nenhum.</param>
    public static IReadOnlyList<ZonePoint> LocalsToShow(
        IEnumerable<ZonePoint>? zonePoints, IEnumerable<string>? activeLocalIds)
    {
        var ids = new HashSet<string>(activeLocalIds ?? [], StringComparer.Ordinal);
        if (ids.Count == 0)
        {
            return [];
        }

        return (zonePoints ?? [])
            .Where(p => p is not null && p.Type == ZonePointType.Local && p.Id is not null && ids.Contains(p.Id))
            .ToArray();
    }
}
