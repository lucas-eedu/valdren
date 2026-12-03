using System.Diagnostics.CodeAnalysis;

namespace Valdren.Server.World.Bosses;

/// <summary>
/// Registro que liga o id do monstro (de <c>data/monsters.json</c>) ao
/// comportamento de chefe em código (item 9 do plano técnico). Chefe sem
/// comportamento registrado usa só as fases dos dados.
/// </summary>
public static class BossBehaviors
{
    private static readonly Dictionary<string, IBossBehavior> ById = Create(new BraskBehavior(), new HeraldBehavior());

    /// <summary>Ids dos monstros com comportamento registrado, em ordem ordinal.</summary>
    public static IReadOnlyList<string> MonsterIds { get; } = ById.Keys.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Acha o comportamento do monstro.</summary>
    /// <returns><c>false</c> se o monstro não tem comportamento registrado.</returns>
    public static bool TryGet(string? monsterId, [NotNullWhen(true)] out IBossBehavior? behavior)
    {
        if (monsterId is not null && ById.TryGetValue(monsterId, out var found))
        {
            behavior = found;
            return true;
        }

        behavior = null;
        return false;
    }

    private static Dictionary<string, IBossBehavior> Create(params IBossBehavior[] behaviors) =>
        behaviors.ToDictionary(b => b.MonsterId, StringComparer.Ordinal);
}
