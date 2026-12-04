using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere as cores do terreno do minimapa: prioridade das camadas, tile sem
/// cor, escurecimento dos bloqueados, saídas e a volta para livre e bloqueado.
/// </summary>
public class MinimapTerrainTests
{
    private const uint Free = 0x3A5A2AFFu;
    private const uint Blocked = 0x2A2A2AFFu;
    private const uint ExitColor = 0xE0C040FFu;

    private static readonly MinimapPalette Palette = new(Free, Blocked, ExitColor, 0.5f);

    private static readonly IReadOnlyList<ZoneTilesetRef> OneTileset = new[] { new ZoneTilesetRef(1, "../tilesets/x.tsj") };

    // Cores falsas por id local (GID = id + 1); id sem entrada não tem cor.
    private static Func<int, int, uint?> Colors(Dictionary<int, uint> byId) =>
        (_, id) => byId.TryGetValue(id, out var color) ? color : null;

    private static ZoneTileLayer Layer(int width, int height, params uint[] gids) =>
        ZoneTileLayer.FromGids(width, height, gids);

    private static ZoneTileLayer Empty(int width, int height) => Layer(width, height, new uint[width * height]);

    private static ZoneMap Map(
        ZoneGrid grid,
        ZoneTileLayer ground,
        ZoneTileLayer? decoration = null,
        ZoneTileLayer? ground2 = null,
        ZoneTileLayer? objects = null,
        ZoneTileLayer? above = null,
        IReadOnlyList<ZoneExit>? exits = null,
        IReadOnlyList<ZoneTilesetRef>? tilesets = null) =>
        new(
            grid,
            exits ?? Array.Empty<ZoneExit>(),
            Array.Empty<ZonePoint>(),
            ground,
            decoration ?? Empty(grid.Width, grid.Height),
            tilesets ?? OneTileset,
            Ground2: ground2,
            Objects: objects,
            Above: above);

    [Fact]
    public void LayerPriority_AboveThenObjectsThenDecorationThenGround2ThenGround()
    {
        // Cinco tiles numa fileira; no tile i, só as camadas de i para baixo têm tile.
        var grid = ZoneGrid.FromRows(new[] { "....." });
        var ground = Layer(5, 1, 1, 1, 1, 1, 1);
        var ground2 = Layer(5, 1, 2, 2, 2, 2, 0);
        var decoration = Layer(5, 1, 3, 3, 3, 0, 0);
        var objects = Layer(5, 1, 4, 4, 0, 0, 0);
        var above = Layer(5, 1, 5, 0, 0, 0, 0);
        var colors = Colors(new() { [0] = 0x000001FFu, [1] = 0x000002FFu, [2] = 0x000003FFu, [3] = 0x000004FFu, [4] = 0x000005FFu });

        var result = MinimapTerrain.Compose(Map(grid, ground, decoration, ground2, objects, above), colors, Palette);

        Assert.Equal(new[] { 0x000005FFu, 0x000004FFu, 0x000003FFu, 0x000002FFu, 0x000001FFu }, result);
    }

    [Fact]
    public void TileWithoutColor_FallsToLayerBelow()
    {
        var grid = ZoneGrid.FromRows(new[] { ".." });
        var ground = Layer(2, 1, 1, 1);
        var above = Layer(2, 1, 9, 0);
        var colors = Colors(new() { [0] = 0x112233FFu });

        var result = MinimapTerrain.Compose(Map(grid, ground, above: above), colors, Palette);

        Assert.Equal(new[] { 0x112233FFu, 0x112233FFu }, result);
    }

    [Fact]
    public void BlockedTileWithColor_IsShaded()
    {
        var grid = ZoneGrid.FromRows(new[] { ".#" });
        var ground = Layer(2, 1, 1, 1);
        var colors = Colors(new() { [0] = 0x80C040FFu });

        var result = MinimapTerrain.Compose(Map(grid, ground), colors, Palette);

        Assert.Equal(new[] { 0x80C040FFu, 0x406020FFu }, result);
    }

    [Fact]
    public void Exit_WinsOverEverything()
    {
        var grid = ZoneGrid.FromRows(new[] { ".#" });
        var ground = Layer(2, 1, 1, 1);
        var above = Layer(2, 1, 1, 1);
        var exits = new[] { new ZoneExit(0, 0, 2, 1, "outra", 0, 0) };
        var colors = Colors(new() { [0] = 0x80C040FFu });

        var result = MinimapTerrain.Compose(Map(grid, ground, above: above, exits: exits), colors, Palette);

        Assert.Equal(new[] { ExitColor, ExitColor }, result);
    }

    [Fact]
    public void MapWithoutTilesetsOrNewLayers_UsesFreeAndBlocked()
    {
        var grid = ZoneGrid.FromRows(new[] { ".#.", "#.." });
        var map = Map(grid, Empty(3, 2), tilesets: Array.Empty<ZoneTilesetRef>());

        var result = MinimapTerrain.Compose(map, (_, _) => throw new InvalidOperationException("sem tiles"), Palette);

        Assert.Equal(new[] { Free, Blocked, Free, Blocked, Free, Free }, result);
    }

    [Fact]
    public void WaterPathBuildingAndForest_StayDistinct()
    {
        // Água, caminho e grama no chão; construção e mata em 'objetos', bloqueadas.
        var grid = ZoneGrid.FromRows(new[] { "..##" });
        var ground = Layer(4, 1, 1, 2, 3, 3);
        var objects = Layer(4, 1, 0, 0, 4, 5);
        var colors = Colors(new()
        {
            [0] = 0x3060C0FFu, // água
            [1] = 0xB09060FFu, // caminho
            [2] = 0x40A040FFu, // grama
            [3] = 0xA04030FFu, // construção
            [4] = 0x206020FFu, // mata
        });

        var result = MinimapTerrain.Compose(Map(grid, ground, objects: objects), colors, Palette);

        Assert.True(result.Distinct().Count() >= 4);
    }

    // Miniaturas falsas por id local (GID = id + 1); id sem entrada é tile todo transparente.
    private static Func<int, int, uint[]?> Minis(Dictionary<int, uint[]> byId) =>
        (_, id) => byId.TryGetValue(id, out var cells) ? cells : null;

    private static uint[] Solid(uint color, int n = 2) => Enumerable.Repeat(color, n * n).ToArray();

    [Fact]
    public void Detailed_HasNPixelsPerTile()
    {
        var grid = ZoneGrid.FromRows(new[] { "...", "..." });
        var map = Map(grid, Empty(3, 2));

        var image = MinimapTerrain.ComposeDetailed(map, Minis(new()), Palette, 4);

        Assert.Equal(12, image.Width);
        Assert.Equal(8, image.Height);
        Assert.All(image.Pixels, p => Assert.Equal(Free, p));
    }

    [Fact]
    public void Detailed_EachCellOfTheMiniatureIsOnePixel()
    {
        var grid = ZoneGrid.FromRows(new[] { "." });
        var ground = Layer(1, 1, 1);
        var minis = Minis(new() { [0] = [0x110000FFu, 0x220000FFu, 0x330000FFu, 0x440000FFu] });

        var image = MinimapTerrain.ComposeDetailed(Map(grid, ground), minis, Palette, 2);

        Assert.Equal(new[] { 0x110000FFu, 0x220000FFu, 0x330000FFu, 0x440000FFu }, image.Pixels);
    }

    [Fact]
    public void Detailed_ComposesTheLayersBottomToTop_WithAlpha()
    {
        // Chão vermelho opaco; objetos com azul a meio alfa na célula 0 e transparente nas outras.
        var grid = ZoneGrid.FromRows(new[] { "." });
        var ground = Layer(1, 1, 1);
        var objects = Layer(1, 1, 2);
        var minis = Minis(new()
        {
            [0] = Solid(0xFF0000FFu),
            [1] = [0x0000FF80u, 0u, 0u, 0u],
        });

        var image = MinimapTerrain.ComposeDetailed(Map(grid, ground, objects: objects), minis, Palette, 2);

        // 255 × 127/255 ≈ 127 de vermelho; 255 × 128/255 = 128 de azul.
        Assert.Equal(0x7F0080FFu, image.Pixels[0]);
        Assert.Equal(0xFF0000FFu, image.Pixels[1]);
    }

    [Fact]
    public void Detailed_UpperOpaqueLayerCoversTheLowerOne()
    {
        var grid = ZoneGrid.FromRows(new[] { "." });
        var ground = Layer(1, 1, 1);
        var above = Layer(1, 1, 2);
        var minis = Minis(new() { [0] = Solid(0xFF0000FFu), [1] = Solid(0x00FF00FFu) });

        var image = MinimapTerrain.ComposeDetailed(Map(grid, ground, above: above), minis, Palette, 2);

        Assert.All(image.Pixels, p => Assert.Equal(0x00FF00FFu, p));
    }

    [Fact]
    public void Detailed_TransparentMiniature_ShowsTheBackground()
    {
        var grid = ZoneGrid.FromRows(new[] { ".#" });
        var ground = Layer(2, 1, 1, 1);
        var minis = Minis(new() { [0] = Solid(0x00000000u, 1) });

        var image = MinimapTerrain.ComposeDetailed(Map(grid, ground), minis, Palette, 1);

        // Livre: o fundo livre; bloqueado: o fundo bloqueado, escurecido.
        Assert.Equal(new[] { Free, 0x151515FFu }, image.Pixels);
    }

    [Fact]
    public void Detailed_BlockedTile_IsShaded()
    {
        var grid = ZoneGrid.FromRows(new[] { ".#" });
        var ground = Layer(2, 1, 1, 1);
        var minis = Minis(new() { [0] = Solid(0x80C040FFu, 1) });

        var image = MinimapTerrain.ComposeDetailed(Map(grid, ground), minis, Palette, 1);

        Assert.Equal(new[] { 0x80C040FFu, 0x406020FFu }, image.Pixels);
    }

    [Fact]
    public void Detailed_Exit_FillsTheWholeTile()
    {
        var grid = ZoneGrid.FromRows(new[] { ".." });
        var ground = Layer(2, 1, 1, 1);
        var exits = new[] { new ZoneExit(1, 0, 1, 1, "outra", 0, 0) };
        var minis = Minis(new() { [0] = Solid(0x80C040FFu) });

        var image = MinimapTerrain.ComposeDetailed(Map(grid, ground, exits: exits), minis, Palette, 2);

        Assert.Equal(0x80C040FFu, image[0, 0]);
        Assert.Equal(ExitColor, image[2, 0]);
        Assert.Equal(ExitColor, image[3, 0]);
        Assert.Equal(ExitColor, image[2, 1]);
        Assert.Equal(ExitColor, image[3, 1]);
    }

    [Fact]
    public void Detailed_ResultIsAlwaysOpaque()
    {
        var grid = ZoneGrid.FromRows(new[] { ".#" });
        var ground = Layer(2, 1, 1, 2);
        var minis = Minis(new() { [0] = Solid(0x12345601u), [1] = Solid(0xABCDEF10u) });
        var palette = Palette with { Free = 0x10101000u, Blocked = 0x20202000u };

        var image = MinimapTerrain.ComposeDetailed(Map(grid, ground), minis, palette, 2);

        Assert.All(image.Pixels, p => Assert.Equal(0xFFu, p & 0xFFu));
    }

    [Fact]
    public void Detailed_MiniatureWithWrongSize_IsRejected()
    {
        var grid = ZoneGrid.FromRows(new[] { "." });
        var ground = Layer(1, 1, 1);
        var minis = Minis(new() { [0] = Solid(0xFF0000FFu, 3) });

        Assert.Throws<ArgumentException>(() => MinimapTerrain.ComposeDetailed(Map(grid, ground), minis, Palette, 2));
    }
}
