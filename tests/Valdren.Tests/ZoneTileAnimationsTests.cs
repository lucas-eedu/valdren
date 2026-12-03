using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>Confere o plano das tiras de animação de tiles para o cliente.</summary>
public class ZoneTileAnimationsTests
{
    private static ZoneTileset Tileset(Dictionary<int, IReadOnlyList<ZoneTileFrame>>? animations = null)
    {
        var tileset = new ZoneTileset("x.png", 128, 128, 4, 16, 32, 32, 0, 0);
        return animations is null ? tileset : tileset with { Animations = animations };
    }

    [Fact]
    public void Plan_WithoutAnimations_IsEmpty()
    {
        Assert.Empty(ZoneTileAnimations.Plan(new[] { Tileset(), Tileset() }));
        Assert.Empty(ZoneTileAnimations.Plan(Array.Empty<ZoneTileset>()));
    }

    [Fact]
    public void Plan_ThreeFrames_KeepsIdsAndDurationsInOrder()
    {
        var frames = new[] { new ZoneTileFrame(4, 200), new ZoneTileFrame(5, 150), new ZoneTileFrame(6, 250) };
        var tileset = Tileset(new Dictionary<int, IReadOnlyList<ZoneTileFrame>> { [4] = frames });

        var strip = Assert.Single(ZoneTileAnimations.Plan(new[] { tileset }));

        Assert.Equal(0, strip.TilesetIndex);
        Assert.Equal(4, strip.LocalId);
        Assert.Equal(1, strip.SourceId);
        Assert.Equal(frames, strip.Frames);
        Assert.Equal(new[] { 0.2, 0.15, 0.25 }, strip.Frames.Select(ZoneTileAnimations.FrameSeconds));
    }

    [Fact]
    public void Plan_TwoTilesets_SourceIdsStartAtCountWithoutRepeating()
    {
        var a = Tileset(new Dictionary<int, IReadOnlyList<ZoneTileFrame>>
        {
            [9] = new[] { new ZoneTileFrame(9, 100), new ZoneTileFrame(10, 100) },
            [2] = new[] { new ZoneTileFrame(2, 100), new ZoneTileFrame(3, 100) },
        });
        var b = Tileset();
        var c = Tileset(new Dictionary<int, IReadOnlyList<ZoneTileFrame>>
        {
            [1] = new[] { new ZoneTileFrame(1, 300), new ZoneTileFrame(0, 300) },
        });

        var plan = ZoneTileAnimations.Plan(new[] { a, b, c });

        Assert.Equal(
            new[] { (0, 2, 3), (0, 9, 4), (2, 1, 5) },
            plan.Select(s => (s.TilesetIndex, s.LocalId, s.SourceId)));
        Assert.Equal(plan.Count, plan.Select(s => s.SourceId).Distinct().Count());
    }
}
