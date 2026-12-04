using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere a classificação dos tiles para o minimapa e os limites da câmera.
/// </summary>
public class ZoneMinimapTests
{
    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    private static ZoneMap Load(string name) => TmjZoneReader.ReadFile(Path.Combine(ZonesDir, name + ".tmj"));

    private static ZoneExit Exit(int x, int y, int width, int height) => new(x, y, width, height, "outra", 0, 0);

    [Fact]
    public void FromGrid_ClassifiesFreeBlockedAndExit_ExitWinsOverBlocked()
    {
        var grid = ZoneGrid.FromRows(new[]
        {
            "##..",
            "#...",
            "..#.",
        });
        var exits = new[] { Exit(0, 0, 1, 2), Exit(3, 2, 1, 1) };

        var minimap = ZoneMinimap.FromGrid(grid, exits);

        Assert.Equal(4, minimap.Width);
        Assert.Equal(3, minimap.Height);
        Assert.Equal(12, minimap.Cells.Count);

        var expected = new[]
        {
            MinimapCell.Exit, MinimapCell.Blocked, MinimapCell.Free, MinimapCell.Free,
            MinimapCell.Exit, MinimapCell.Free, MinimapCell.Free, MinimapCell.Free,
            MinimapCell.Free, MinimapCell.Free, MinimapCell.Blocked, MinimapCell.Exit,
        };
        Assert.Equal(expected, minimap.Cells);
    }

    [Fact]
    public void Cells_AreInRowOrder()
    {
        var grid = ZoneGrid.FromRows(new[] { "..#", "#.." });

        var minimap = ZoneMinimap.FromGrid(grid, Array.Empty<ZoneExit>());

        for (var y = 0; y < minimap.Height; y++)
        {
            for (var x = 0; x < minimap.Width; x++)
            {
                Assert.Equal(minimap.Get(x, y), minimap.Cells[(y * minimap.Width) + x]);
                Assert.Equal(grid.IsBlocked(x, y) ? MinimapCell.Blocked : MinimapCell.Free, minimap.Get(x, y));
            }
        }
    }

    [Fact]
    public void Get_OutsideBounds_IsBlocked()
    {
        var minimap = ZoneMinimap.FromGrid(ZoneGrid.FromRows(new[] { ".." }), Array.Empty<ZoneExit>());

        Assert.Equal(MinimapCell.Blocked, minimap.Get(-1, 0));
        Assert.Equal(MinimapCell.Blocked, minimap.Get(2, 0));
        Assert.Equal(MinimapCell.Blocked, minimap.Get(0, 1));
    }

    [Fact]
    public void FromGrid_ExitPartlyOutsideGrid_IsClipped()
    {
        var grid = ZoneGrid.FromRows(new[] { "...", "..." });

        var minimap = ZoneMinimap.FromGrid(grid, new[] { Exit(-1, 1, 3, 5) });

        Assert.Equal(MinimapCell.Free, minimap.Get(0, 0));
        Assert.Equal(MinimapCell.Exit, minimap.Get(0, 1));
        Assert.Equal(MinimapCell.Exit, minimap.Get(1, 1));
        Assert.Equal(MinimapCell.Free, minimap.Get(2, 1));
    }

    [Theory]
    [InlineData("vila-de-tharn")]
    [InlineData("pastos-do-moinho")]
    [InlineData("vau-do-tharn")]
    [InlineData("colinas-do-vigia")]
    [InlineData("granjas-queimadas")]
    [InlineData("orla-da-mata")]
    [InlineData("pedreira-velha")]
    [InlineData("guarnicao-caida")]
    public void TharnZones_ExitTilesAreExit_RestFollowsGrid(string name)
    {
        var map = Load(name);

        var minimap = ZoneMinimap.FromMap(map);

        Assert.Equal(map.Grid.Width, minimap.Width);
        Assert.Equal(map.Grid.Height, minimap.Height);
        Assert.NotEmpty(map.Exits);

        for (var y = 0; y < minimap.Height; y++)
        {
            for (var x = 0; x < minimap.Width; x++)
            {
                var inExit = map.Exits.Any(e => x >= e.X && x < e.X + e.Width && y >= e.Y && y < e.Y + e.Height);
                var expected = inExit
                    ? MinimapCell.Exit
                    : map.Grid.IsBlocked(x, y) ? MinimapCell.Blocked : MinimapCell.Free;
                Assert.Equal(expected, minimap.Get(x, y));
            }
        }
    }

    [Theory]
    [InlineData("vila-de-tharn")]
    [InlineData("pastos-do-moinho")]
    [InlineData("vau-do-tharn")]
    [InlineData("colinas-do-vigia")]
    [InlineData("granjas-queimadas")]
    [InlineData("orla-da-mata")]
    [InlineData("pedreira-velha")]
    [InlineData("guarnicao-caida")]
    public void TharnZones_BorderExitsAppearAsExit_AndBothFreeAndBlockedExist(string name)
    {
        var map = Load(name);
        var minimap = ZoneMinimap.FromMap(map);

        foreach (var exit in map.Exits)
        {
            Assert.Equal(MinimapCell.Exit, minimap.Get(exit.X, exit.Y));
            Assert.Equal(MinimapCell.Exit, minimap.Get(exit.X + exit.Width - 1, exit.Y + exit.Height - 1));
            Assert.True(
                exit.X == 0 || exit.Y == 0 || exit.X + exit.Width == minimap.Width || exit.Y + exit.Height == minimap.Height,
                "Saída esperada numa borda da zona.");
        }

        Assert.Contains(MinimapCell.Free, minimap.Cells);
        Assert.Contains(MinimapCell.Blocked, minimap.Cells);
    }

    [Fact]
    public void CameraBounds_ForZone_UsesZoneSizeInPixels()
    {
        var bounds = CameraBounds.ForZone(160, 120);

        Assert.Equal(new CameraBounds(0, 0, 160 * 32, 120 * 32), bounds);
    }

    [Fact]
    public void CameraBounds_ForGrid_UsesTileSizeOf32()
    {
        var grid = ZoneGrid.FromRows(new[] { "...", "..." });

        var bounds = CameraBounds.ForZone(grid);

        Assert.Equal(0, bounds.Left);
        Assert.Equal(0, bounds.Top);
        Assert.Equal(96, bounds.Right);
        Assert.Equal(64, bounds.Bottom);
    }

    [Fact]
    public void CameraBounds_TharnVila_Is3072x3072()
    {
        // A Vila do gerador v2 tem 96 × 96 tiles de 32 px (issue #146).
        var bounds = CameraBounds.ForZone(Load("vila-de-tharn").Grid);

        Assert.Equal(new CameraBounds(0, 0, 3072, 3072), bounds);
    }

    [Theory]
    [InlineData(0, 10, 32)]
    [InlineData(10, 0, 32)]
    [InlineData(10, 10, 0)]
    [InlineData(-1, 10, 32)]
    public void CameraBounds_NonPositiveValues_Throw(int width, int height, int tileSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CameraBounds.ForZone(width, height, tileSize));
    }
}
