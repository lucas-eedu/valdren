using Valdren.Shared.World;

namespace Valdren.Shared.Navigation;

/// <summary>
/// Rota entre zonas para a caminhada automática (ver
/// <c>docs/tecnico/caminhada-automatica.md</c>): a menor sequência de zonas,
/// pelas saídas de cada uma, da zona atual até uma zona que contém o destino.
/// Função pura e determinística, sem Godot.
/// </summary>
/// <remarks>
/// Busca em largura pelo menor número de travessias. PROVISÓRIO: o empate é
/// resolvido pelo id da zona de destino em ordem ordinal (e, para a mesma
/// zona, pela primeira saída na ordem do arquivo, ver
/// <see cref="ExitsTo"/>). Saída para uma zona que não está no dicionário é
/// ignorada, como no servidor, que não a ativa.
/// </remarks>
public static class ZoneRouteFinder
{
    /// <summary>A menor sequência de zonas até uma zona de destino.</summary>
    /// <param name="exitsByZone">Saídas de cada zona conhecida, por id da zona.</param>
    /// <param name="currentZone">Zona atual.</param>
    /// <param name="targetZones">Zonas que contêm o destino.</param>
    /// <returns>
    /// As zonas da rota, começando na atual e terminando numa zona de destino
    /// (só a atual quando ela já contém o destino); <c>null</c> sem rota.
    /// </returns>
    public static IReadOnlyList<string>? Find(
        IReadOnlyDictionary<string, IReadOnlyList<ZoneExit>> exitsByZone,
        string currentZone,
        IEnumerable<string> targetZones)
    {
        ArgumentNullException.ThrowIfNull(exitsByZone);
        ArgumentNullException.ThrowIfNull(currentZone);
        ArgumentNullException.ThrowIfNull(targetZones);

        var targets = new HashSet<string>(targetZones, StringComparer.Ordinal);
        if (targets.Count == 0)
        {
            return null;
        }

        if (targets.Contains(currentZone))
        {
            return [currentZone];
        }

        var cameFrom = new Dictionary<string, string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal) { currentZone };
        var queue = new Queue<string>();
        queue.Enqueue(currentZone);

        while (queue.Count > 0)
        {
            var zone = queue.Dequeue();
            if (!exitsByZone.TryGetValue(zone, out var exits) || exits is null)
            {
                continue;
            }

            var neighbors = exits
                .Where(e => e is not null && e.DestinationZone is not null && exitsByZone.ContainsKey(e.DestinationZone))
                .Select(e => e.DestinationZone)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal);

            foreach (var next in neighbors)
            {
                if (!visited.Add(next))
                {
                    continue;
                }

                cameFrom[next] = zone;
                if (targets.Contains(next))
                {
                    return Rebuild(cameFrom, currentZone, next);
                }

                queue.Enqueue(next);
            }
        }

        return null;
    }

    /// <summary>
    /// As saídas da lista que levam à zona dada, na ordem do arquivo, como
    /// retângulos de tiles.
    /// </summary>
    public static IReadOnlyList<TileBounds> ExitsTo(IEnumerable<ZoneExit>? exits, string zoneId) =>
        (exits ?? [])
            .Where(e => e is not null && string.Equals(e.DestinationZone, zoneId, StringComparison.Ordinal))
            .Select(Bounds)
            .ToArray();

    /// <summary>O retângulo de tiles da saída (bordas incluídas).</summary>
    public static TileBounds Bounds(ZoneExit exit)
    {
        ArgumentNullException.ThrowIfNull(exit);
        return new TileBounds(exit.X, exit.Y, exit.X + exit.Width - 1, exit.Y + exit.Height - 1);
    }

    private static List<string> Rebuild(Dictionary<string, string> cameFrom, string start, string end)
    {
        var route = new List<string> { end };
        var zone = end;
        while (!string.Equals(zone, start, StringComparison.Ordinal))
        {
            zone = cameFrom[zone];
            route.Add(zone);
        }

        route.Reverse();
        return route;
    }
}
