using Valdren.Shared.World;

namespace Valdren.Tests;

public class ZoneLightsTests
{
    private const string MapPath = "data/zones/teste.tmj";

    private static readonly ZoneColor Fire = new(0xFF, 0xB4, 0x5A);

    // ---- ZoneColor ----

    [Theory]
    [InlineData("#102030", 0x10, 0x20, 0x30)]
    [InlineData("#ff102030", 0x10, 0x20, 0x30)]
    [InlineData("#00ABCDEF", 0xAB, 0xCD, 0xEF)]
    [InlineData("#abcdef", 0xAB, 0xCD, 0xEF)]
    public void TryParseTiled_AcceptsRgbAndArgb(string text, int r, int g, int b)
    {
        Assert.True(ZoneColor.TryParseTiled(text, out var color));
        Assert.Equal(new ZoneColor((byte)r, (byte)g, (byte)b), color);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("102030")]
    [InlineData("#10203")]
    [InlineData("#1020304")]
    [InlineData("#1020304050")]
    [InlineData("#10203g")]
    [InlineData("#+12345")]
    [InlineData("vermelho")]
    public void TryParseTiled_RejectsOtherFormats(string? text)
    {
        Assert.False(ZoneColor.TryParseTiled(text, out var color));
        Assert.Equal(default, color);
    }

    [Fact]
    public void Luminance_GoesFromBlackToWhite()
    {
        Assert.Equal(0.0, new ZoneColor(0, 0, 0).Luminance, 6);
        Assert.Equal(1.0, ZoneColor.White.Luminance, 6);
        Assert.Equal(0.7152, new ZoneColor(0, 255, 0).Luminance, 6);
    }

    // ---- IsDark ----

    [Fact]
    public void IsDark_WithoutAmbient_IsFalse()
    {
        Assert.False(ZoneLights.IsDark(null));
    }

    [Theory]
    [InlineData(0x30, 0x30, 0x50, true)]
    [InlineData(0x00, 0x00, 0x00, true)]
    [InlineData(0xFF, 0xFF, 0xFF, false)]
    [InlineData(0xC0, 0xC0, 0xC0, false)]
    public void IsDark_UsesLuminanceThreshold(int r, int g, int b, bool expected)
    {
        Assert.Equal(expected, ZoneLights.IsDark(new ZoneColor((byte)r, (byte)g, (byte)b)));
    }

    [Fact]
    public void IsDark_JustBelowAndAtThreshold()
    {
        // Cinza 127 tem luminância 0,498; cinza 128, 0,502.
        Assert.True(ZoneLights.IsDark(new ZoneColor(127, 127, 127)));
        Assert.False(ZoneLights.IsDark(new ZoneColor(128, 128, 128)));
    }

    // ---- Collect ----

    private static ZoneTileset Tileset(IReadOnlyDictionary<int, ZoneTileLight>? lights = null)
    {
        var tileset = new ZoneTileset("a.png", 128, 128, 4, 16, 32, 32, 0, 0);
        return lights is null ? tileset : tileset with { LightTiles = lights };
    }

    private static ZoneTileLayer Layer(params uint[] gids) => ZoneTileLayer.FromGids(3, 2, gids);

    private static ZoneMap MapWith(
        ZoneTileLayer ground,
        ZoneTileLayer? objects = null,
        ZoneTileLayer? above = null,
        IReadOnlyList<ZoneLight>? points = null)
    {
        var empty = Layer(0, 0, 0, 0, 0, 0);
        return new ZoneMap(
            ZoneGrid.FromBlocked(3, 2, new bool[6]),
            [],
            [],
            ground,
            empty,
            [new ZoneTilesetRef(1, "a.tsj")],
            Objects: objects,
            Above: above,
            Lights: points);
    }

    [Fact]
    public void Collect_WithoutLightsAnywhere_IsEmpty()
    {
        var map = MapWith(Layer(1, 2, 3, 4, 5, 6));

        Assert.Empty(ZoneLights.Collect(map, [Tileset()], MapPath));
    }

    [Fact]
    public void Collect_PointsComeFirstThenTilesInDrawOrder()
    {
        var torch = new ZoneTileLight(Fire, 3);
        var blue = new ZoneTileLight(new ZoneColor(0, 0, 255), 5);
        var lights = new Dictionary<int, ZoneTileLight> { [2] = torch, [7] = blue };
        var point = new ZoneLight(10f, 20f, 4, ZoneColor.White);

        // GID = firstgid 1 + id local: id 2 é GID 3; id 7 é GID 8.
        var map = MapWith(
            ground: Layer(0, 0, 0, 0, 0, 3),
            objects: Layer(0, 8, 0, 0, 0, 0),
            above: Layer(3, 0, 0, 0, 0, 0),
            points: [point]);

        var collected = ZoneLights.Collect(map, [Tileset(lights)], MapPath);

        Assert.Equal(
            new[]
            {
                point,
                new ZoneLight(80f, 48f, 3, Fire),
                new ZoneLight(48f, 16f, 5, new ZoneColor(0, 0, 255)),
                new ZoneLight(16f, 16f, 3, Fire),
            },
            collected);
    }

    [Fact]
    public void Collect_FlippedTile_StillGivesLight()
    {
        var lights = new Dictionary<int, ZoneTileLight> { [2] = new(Fire, 3) };

        // GID 3 com os bits de espelhamento horizontal e vertical.
        var map = MapWith(Layer(0, 3u | 0x80000000u | 0x40000000u, 0, 0, 0, 0));

        Assert.Equal([new ZoneLight(48f, 16f, 3, Fire)], ZoneLights.Collect(map, [Tileset(lights)], MapPath));
    }

    [Fact]
    public void Collect_OnlyPoints_WhenNoTileHasLight()
    {
        var point = new ZoneLight(1f, 2f, 1, Fire);
        var map = MapWith(Layer(1, 1, 1, 1, 1, 1), points: [point]);

        Assert.Equal([point], ZoneLights.Collect(map, [Tileset()], MapPath));
    }

    // ---- SelectVisible ----

    private static ZoneLight At(float x, float y, int radius = 1) => new(x, y, radius, Fire);

    [Fact]
    public void SelectVisible_LightOutsideCamera_IsLeftOut()
    {
        var inside = At(50f, 50f);
        var farRight = At(300f, 50f);
        var farAbove = At(50f, -100f);

        var chosen = ZoneLights.SelectVisible([inside, farRight, farAbove], 0f, 0f, 100f, 100f, 30);

        Assert.Equal([inside], chosen);
    }

    [Fact]
    public void SelectVisible_LightOutsideButReachingCamera_IsKept()
    {
        // Centro 60 px fora da borda direita, raio de 2 tiles (64 px): o brilho entra.
        var reaching = At(160f, 50f, radius: 2);
        var notReaching = At(170f, 50f, radius: 2);

        var chosen = ZoneLights.SelectVisible([reaching, notReaching], 0f, 0f, 100f, 100f, 30);

        Assert.Equal([reaching], chosen);
    }

    [Fact]
    public void SelectVisible_RespectsLimit_KeepingTheClosestToCenter()
    {
        var far = At(0f, 0f);
        var near = At(55f, 50f);
        var middle = At(80f, 80f);

        var chosen = ZoneLights.SelectVisible([far, near, middle], 0f, 0f, 100f, 100f, 2);

        Assert.Equal([near, middle], chosen);
    }

    [Fact]
    public void SelectVisible_SameDistance_KeepsListOrder()
    {
        var left = At(40f, 50f);
        var right = At(60f, 50f);
        var up = At(50f, 40f);

        Assert.Equal([left, right, up], ZoneLights.SelectVisible([left, right, up], 0f, 0f, 100f, 100f, 30));
        Assert.Equal([up, right], ZoneLights.SelectVisible([up, right, left], 0f, 0f, 100f, 100f, 2));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void SelectVisible_ZeroLimit_ChoosesNothing(int max)
    {
        Assert.Empty(ZoneLights.SelectVisible([At(50f, 50f)], 0f, 0f, 100f, 100f, max));
    }

    // ---- Flicker ----

    [Fact]
    public void Flicker_StaysWithinProvisionalRange()
    {
        for (var i = 0; i < 2000; i++)
        {
            var seconds = i * 0.0137;
            var x = (i % 37) * 32f;
            var y = (i % 23) * 32f;

            var energy = ZoneLights.Flicker(seconds, x, y);
            var scale = ZoneLights.FlickerScale(seconds, x, y);

            Assert.InRange(energy, 1.0 - ZoneLights.FlickerEnergyAmplitude, 1.0 + ZoneLights.FlickerEnergyAmplitude);
            Assert.InRange(scale, 1.0 - ZoneLights.FlickerScaleAmplitude, 1.0 + ZoneLights.FlickerScaleAmplitude);
        }
    }

    [Fact]
    public void Flicker_IsDeterministicAndChangesOverTime()
    {
        Assert.Equal(ZoneLights.Flicker(1.25, 80f, 48f), ZoneLights.Flicker(1.25, 80f, 48f));

        var values = Enumerable.Range(0, 20).Select(i => ZoneLights.Flicker(i * 0.1, 80f, 48f)).Distinct().Count();
        Assert.True(values > 1, "A oscilação precisa mudar com o tempo.");
    }

    [Fact]
    public void Flicker_PhaseDependsOnPosition()
    {
        Assert.NotEqual(ZoneLights.Flicker(0.0, 16f, 16f), ZoneLights.Flicker(0.0, 208f, 112f));
    }

    // ---- ReadabilityCompensation ----

    [Fact]
    public void ReadabilityCompensation_WithoutAmbient_IsNeutral()
    {
        Assert.Equal((1f, 1f, 1f), ZoneLights.ReadabilityCompensation(null));
    }

    [Fact]
    public void ReadabilityCompensation_UndoesAmbientWithCeiling()
    {
        var (r, g, b) = ZoneLights.ReadabilityCompensation(new ZoneColor(255, 51, 0));

        Assert.Equal(1.0, (double)r, 4);
        Assert.Equal(5.0, (double)g, 4);
        Assert.Equal(ZoneLights.MaxReadabilityCompensation, b);
    }
}
