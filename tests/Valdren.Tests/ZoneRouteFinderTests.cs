using Valdren.Shared.Navigation;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Rota entre zonas da caminhada automática (#228): menor número de
/// travessias, saídas para zonas desconhecidas ignoradas, <c>null</c> sem rota
/// e empate decidido pelo id da zona.
/// </summary>
public class ZoneRouteFinderTests
{
    private static ZoneExit Exit(string to, int x = 0, int y = 0) => new(x, y, 1, 1, to, 0, 0);

    private static Dictionary<string, IReadOnlyList<ZoneExit>> Graph(params (string From, ZoneExit[] Exits)[] zones)
    {
        var graph = new Dictionary<string, IReadOnlyList<ZoneExit>>(StringComparer.Ordinal);
        foreach (var (from, exits) in zones)
        {
            graph[from] = exits;
        }

        return graph;
    }

    [Fact]
    public void TargetIsTheCurrentZone_IsOnlyIt()
    {
        var graph = Graph(("a", [Exit("b")]), ("b", [Exit("a")]));

        Assert.Equal(["a"], ZoneRouteFinder.Find(graph, "a", ["a", "b"]));
    }

    [Fact]
    public void FindsTheShortestRoute()
    {
        // a → b → c → d tem 3 travessias; a → x → d, só 2.
        var graph = Graph(
            ("a", [Exit("b"), Exit("x")]),
            ("b", [Exit("a"), Exit("c")]),
            ("c", [Exit("b"), Exit("d")]),
            ("d", [Exit("c")]),
            ("x", [Exit("a"), Exit("d")]));

        Assert.Equal(["a", "x", "d"], ZoneRouteFinder.Find(graph, "a", ["d"]));
    }

    [Fact]
    public void IgnoresExitsToUnknownZones()
    {
        var graph = Graph(("a", [Exit("fantasma"), Exit("b")]), ("b", [Exit("a")]));

        Assert.Null(ZoneRouteFinder.Find(graph, "a", ["fantasma"]));
        Assert.Equal(["a", "b"], ZoneRouteFinder.Find(graph, "a", ["b"]));
    }

    [Fact]
    public void NoRoute_IsNull()
    {
        var graph = Graph(("a", [Exit("b")]), ("b", [Exit("a")]), ("c", [Exit("a")]));

        Assert.Null(ZoneRouteFinder.Find(graph, "a", ["c"]));
    }

    [Fact]
    public void NoTargets_IsNull()
    {
        var graph = Graph(("a", [Exit("b")]), ("b", [Exit("a")]));

        Assert.Null(ZoneRouteFinder.Find(graph, "a", []));
    }

    [Fact]
    public void Tie_PicksTheSmallestZoneIdFirst()
    {
        // a → m → z e a → b → z: as duas com 2 travessias; "b" vem antes de "m".
        var graph = Graph(
            ("a", [Exit("m"), Exit("b")]),
            ("b", [Exit("z")]),
            ("m", [Exit("z")]),
            ("z", [Exit("a")]));

        Assert.Equal(["a", "b", "z"], ZoneRouteFinder.Find(graph, "a", ["z"]));
        Assert.Equal(["a", "b", "z"], ZoneRouteFinder.Find(graph, "a", ["z"]));
    }

    [Fact]
    public void SeveralTargets_PicksTheNearest()
    {
        var graph = Graph(
            ("a", [Exit("b")]),
            ("b", [Exit("a"), Exit("c")]),
            ("c", [Exit("b")]));

        Assert.Equal(["a", "b"], ZoneRouteFinder.Find(graph, "a", ["c", "b"]));
    }

    [Fact]
    public void ExitsTo_KeepsFileOrderAndBounds()
    {
        ZoneExit[] exits = [new(1, 2, 3, 1, "b", 0, 0), new(5, 5, 1, 1, "c", 0, 0), new(0, 0, 1, 2, "b", 0, 0)];

        Assert.Equal(
            [new TileBounds(1, 2, 3, 2), new TileBounds(0, 0, 0, 1)],
            ZoneRouteFinder.ExitsTo(exits, "b"));
    }
}
