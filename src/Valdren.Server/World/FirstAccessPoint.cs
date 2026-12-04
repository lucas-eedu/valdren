using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Onde nasce o personagem novo e qual missão ele já tem ativa (ver
/// <c>docs/tecnico/personagens.md</c>; decidido por delegação, 2026-12-03, a
/// revisar). A missão 1 é a primeira missão <c>principal</c> sem
/// <c>requiredQuests</c>, na ordem de <c>data/quests.json</c>; o tile é o
/// vizinho ortogonal do ponto <c>npc</c> de quem dá essa missão, testado na
/// ordem sul, leste, oeste e norte (os NPCs são desenhados virados para
/// baixo, então o sul é a frente deles). Sem missão, sem NPC ou sem vizinho
/// que sirva, vale o ponto <c>entrada</c> da zona inicial, com uma linha de log.
/// </summary>
/// <param name="ZoneId">Zona de nascimento.</param>
/// <param name="X">Coluna do tile de nascimento.</param>
/// <param name="Y">Fileira do tile de nascimento.</param>
/// <param name="QuestId">Missão 1, que o personagem novo já tem ativa; <c>null</c> se não há.</param>
public sealed record FirstAccessPoint(string ZoneId, int X, int Y, string? QuestId)
{
    /// <summary>Vizinhos ortogonais do NPC, na ordem testada: sul, leste, oeste e norte.</summary>
    public static IReadOnlyList<(int Dx, int Dy)> NeighborOrder { get; } = [(0, 1), (1, 0), (-1, 0), (0, -1)];

    /// <summary>
    /// A missão 1: a primeira missão <c>principal</c> sem <c>requiredQuests</c>,
    /// na ordem de <see cref="GameData.Quests"/>.
    /// </summary>
    /// <returns><c>null</c> se não há nenhuma.</returns>
    public static QuestData? FirstMainQuest(GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        return gameData.Quests.FirstOrDefault(q => q.Category == QuestCategory.Main && q.RequiredQuests.Count == 0);
    }

    /// <summary>
    /// Resolve o ponto do primeiro acesso no mundo carregado: procura o NPC
    /// na zona inicial e depois nas outras, na ordem de carga (ordem ordinal
    /// do id, como o <see cref="WorldLoader"/> lê os arquivos).
    /// </summary>
    public static FirstAccessPoint Resolve(GameWorld world, GameData gameData, TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Resolve(world.StartZone, world.Zones.Values.OrderBy(z => z.ZoneId, StringComparer.Ordinal), gameData, log);
    }

    /// <summary>
    /// Resolve o ponto do primeiro acesso: procura o ponto <c>npc</c> de quem
    /// dá a missão 1 primeiro em <paramref name="startZone"/> e depois em
    /// <paramref name="zones"/>, na ordem dada. Fica com o primeiro vizinho
    /// (<see cref="NeighborOrder"/>) livre na grade, fora de saída e fora do
    /// ponto de outro NPC. Nunca lança por causa dos dados: qualquer falha
    /// volta ao ponto <c>entrada</c> da zona inicial, com uma linha de log, e
    /// a missão continua valendo se existir.
    /// </summary>
    /// <param name="startZone">Zona inicial, com ponto de entrada.</param>
    /// <param name="zones">Todas as zonas, na ordem de carga (a inicial pode estar entre elas).</param>
    /// <param name="gameData">Dados do jogo (as missões).</param>
    /// <param name="log">Onde escrever a volta ao ponto de entrada.</param>
    /// <exception cref="ArgumentException">A zona inicial não tem ponto de entrada.</exception>
    public static FirstAccessPoint Resolve(Zone startZone, IEnumerable<Zone> zones, GameData gameData, TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(startZone);
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(log);

        if (!startZone.TryGetEntry(out var entryX, out var entryY))
        {
            throw new ArgumentException($"A zona inicial '{startZone.ZoneId}' não tem ponto de entrada.", nameof(startZone));
        }

        FirstAccessPoint Fallback(string? questId, string reason)
        {
            log.WriteLine(
                $"Primeiro acesso no ponto de entrada ({entryX}, {entryY}) da zona '{startZone.ZoneId}': {reason}.");
            return new FirstAccessPoint(startZone.ZoneId, entryX, entryY, questId);
        }

        var quest = FirstMainQuest(gameData);
        if (quest is null)
        {
            return Fallback(null, "não há missão principal sem pré-requisito em data/quests.json");
        }

        var searched = new List<Zone> { startZone };
        searched.AddRange(zones.Where(z => !ReferenceEquals(z, startZone)));
        foreach (var zone in searched)
        {
            if (!TryFindNpc(zone, quest.GiverNpcId, out var npcX, out var npcY))
            {
                continue;
            }

            foreach (var (dx, dy) in NeighborOrder)
            {
                var x = npcX + dx;
                var y = npcY + dy;
                if (IsBirthTile(zone, x, y))
                {
                    return new FirstAccessPoint(zone.ZoneId, x, y, quest.Id);
                }
            }

            return Fallback(
                quest.Id,
                $"nenhum vizinho do NPC '{quest.GiverNpcId}' ({npcX}, {npcY}) da zona '{zone.ZoneId}' está livre");
        }

        return Fallback(
            quest.Id,
            $"o NPC '{quest.GiverNpcId}', que dá a missão '{quest.Id}', não está em nenhuma zona carregada");
    }

    /// <summary>Acha o primeiro ponto <c>npc</c> da zona com o id dado.</summary>
    private static bool TryFindNpc(Zone zone, string npcId, out int x, out int y)
    {
        foreach (var entityId in zone.NpcEntityIds)
        {
            if (zone.TryGetNpcId(entityId, out var found)
                && string.Equals(found, npcId, StringComparison.Ordinal)
                && zone.TryGetEntityById(entityId, out var info))
            {
                (x, y) = (info.X, info.Y);
                return true;
            }
        }

        (x, y) = (0, 0);
        return false;
    }

    /// <summary>Tile livre na grade, fora de saída e fora do ponto de qualquer NPC.</summary>
    private static bool IsBirthTile(Zone zone, int x, int y)
    {
        if (!zone.IsFreeTile(x, y) || zone.Exits.Any(e => IsInside(e, x, y)))
        {
            return false;
        }

        foreach (var entityId in zone.NpcEntityIds)
        {
            if (zone.TryGetEntityById(entityId, out var info) && info.X == x && info.Y == y)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsInside(ZoneExit exit, int x, int y) =>
        x >= exit.X && x < exit.X + exit.Width && y >= exit.Y && y < exit.Y + exit.Height;
}
