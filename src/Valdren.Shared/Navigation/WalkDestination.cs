using Valdren.Shared.World;

namespace Valdren.Shared.Navigation;

/// <summary>
/// Destino da caminhada automática (ver
/// <c>docs/tecnico/caminhada-automatica.md</c>): as áreas de chegada em cada
/// zona e, quando o destino é um NPC, o id dele e os tiles dos pontos
/// <c>npc</c> dele por zona (para o diálogo abrir na chegada).
/// </summary>
public sealed class WalkDestination
{
    /// <param name="displayName">Nome de exibição (aviso "Caminhando até ...").</param>
    /// <param name="areas">Áreas de chegada por id de zona; zona sem área é ignorada.</param>
    /// <param name="npcId">Id do NPC do destino; <c>null</c> quando não é NPC.</param>
    /// <param name="npcTiles">Tiles dos pontos <c>npc</c> por zona; nulo é nenhum.</param>
    /// <param name="allowsExitTiles">
    /// Se a área final pode ficar sobre uma saída (o clique no chão: o jogador
    /// escolheu o tile, mesmo que ele troque de zona).
    /// </param>
    public WalkDestination(
        string displayName,
        IReadOnlyDictionary<string, IReadOnlyList<TileBounds>> areas,
        string? npcId = null,
        IReadOnlyDictionary<string, IReadOnlyList<(int X, int Y)>>? npcTiles = null,
        bool allowsExitTiles = false)
    {
        ArgumentNullException.ThrowIfNull(areas);
        DisplayName = displayName ?? string.Empty;
        Areas = areas
            .Where(pair => pair.Key is not null && pair.Value is { Count: > 0 })
            .ToDictionary(pair => pair.Key, pair => (IReadOnlyList<TileBounds>)pair.Value.ToArray(), StringComparer.Ordinal);
        NpcId = npcId;
        NpcTiles = (npcTiles ?? new Dictionary<string, IReadOnlyList<(int X, int Y)>>())
            .ToDictionary(pair => pair.Key, pair => (IReadOnlyList<(int X, int Y)>)pair.Value.ToArray(), StringComparer.Ordinal);
        AllowsExitTiles = allowsExitTiles;
    }

    /// <summary>Nome de exibição do destino.</summary>
    public string DisplayName { get; }

    /// <summary>Áreas de chegada por zona (só zonas com pelo menos uma área).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<TileBounds>> Areas { get; }

    /// <summary>Id do NPC do destino; <c>null</c> quando o destino não é NPC.</summary>
    public string? NpcId { get; }

    /// <summary>Tiles dos pontos <c>npc</c> do destino, por zona.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<(int X, int Y)>> NpcTiles { get; }

    /// <summary>Se a área final pode ficar sobre uma saída da zona.</summary>
    public bool AllowsExitTiles { get; }

    /// <summary>As áreas de chegada na zona; vazia se o destino não está nela.</summary>
    public IReadOnlyList<TileBounds> AreasIn(string? zoneId) =>
        zoneId is not null && Areas.TryGetValue(zoneId, out var areas) ? areas : [];

    /// <summary>
    /// Destino de um tile (clique no chão): uma zona, área de 1 tile, sem NPC
    /// e com saída permitida.
    /// </summary>
    public static WalkDestination ToTile(string zoneId, int x, int y, string displayName = "")
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        var areas = new Dictionary<string, IReadOnlyList<TileBounds>>(StringComparer.Ordinal)
        {
            [zoneId] = [new TileBounds(x, y, x, y)],
        };
        return new WalkDestination(displayName, areas, allowsExitTiles: true);
    }
}
