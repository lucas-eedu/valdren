using Valdren.Shared.World;

namespace Valdren.Tests;

public class ZoneAssetsTests
{
    private const string MapPath = "data/zones/vila-de-tharn.tmj";

    private static readonly ZoneTilesetRef[] TwoTilesets =
    {
        new(1, "../tilesets/a.tsj"),
        new(11, "../tilesets/b.tsj"),
    };

    [Theory]
    [InlineData("vila-de-tharn")]
    [InlineData("pastos-do-moinho")]
    [InlineData("zona1")]
    [InlineData("a")]
    public void IsValidZoneId_AcceptsLowercaseDigitsAndHyphen(string id)
    {
        Assert.True(ZoneAssets.IsValidZoneId(id));
        Assert.Equal($"data/zones/{id}.tmj", ZoneAssets.ZoneResourcePath(id));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("../x")]
    [InlineData("..")]
    [InlineData("Vila")]
    [InlineData("vila de tharn")]
    [InlineData("vila_de_tharn")]
    [InlineData("zonas/vila")]
    [InlineData("zonas\\vila")]
    [InlineData("vila.tmj")]
    [InlineData("vilá")]
    public void IsValidZoneId_RejectsAnythingElse(string? id)
    {
        Assert.False(ZoneAssets.IsValidZoneId(id));
        if (id is not null)
        {
            Assert.Throws<ArgumentException>(() => ZoneAssets.ZoneResourcePath(id));
        }
    }

    [Theory]
    [InlineData("../tilesets/provisorio.tsj", "data/tilesets/provisorio.tsj")]
    [InlineData("./outra.tmj", "data/zones/outra.tmj")]
    [InlineData("sub/x.tsj", "data/zones/sub/x.tsj")]
    [InlineData("../../data/tilesets/a.tsj", "data/tilesets/a.tsj")]
    public void ResolveRelativePath_FromZoneFolder(string relative, string expected)
    {
        Assert.Equal(expected, ZoneAssets.ResolveRelativePath(MapPath, relative));
    }

    [Fact]
    public void ResolveRelativePath_ImageNextToTileset()
    {
        Assert.Equal(
            "data/tilesets/provisorio.png",
            ZoneAssets.ResolveRelativePath("data/tilesets/provisorio.tsj", "provisorio.png"));
    }

    [Theory]
    [InlineData("../../segredo.txt")]
    [InlineData("../../../x.tsj")]
    [InlineData("../../outra/x.tsj")]
    [InlineData("/etc/x.tsj")]
    [InlineData("C:/x.tsj")]
    [InlineData("..\\tilesets\\x.tsj")]
    [InlineData("")]
    [InlineData("../tilesets//x.tsj")]
    public void ResolveRelativePath_OutsideDataOrMalformed_IsRejected(string relative)
    {
        var ex = Assert.Throws<ZoneFormatException>(() => ZoneAssets.ResolveRelativePath(MapPath, relative));

        Assert.Equal(MapPath, ex.SourceName);
    }

    [Fact]
    public void SplitGid_Zero_IsEmpty()
    {
        Assert.Null(ZoneAssets.SplitGid(0, TwoTilesets, MapPath));
    }

    [Fact]
    public void SplitGid_OnlyFlipBits_IsEmpty()
    {
        Assert.Null(ZoneAssets.SplitGid(0x80000000, TwoTilesets, MapPath));
    }

    [Theory]
    [InlineData(1u, 0, 0)]
    [InlineData(10u, 0, 9)]
    [InlineData(11u, 1, 0)]
    [InlineData(15u, 1, 4)]
    public void SplitGid_PicksLargestFirstGidNotAboveGid(uint gid, int tileset, int localId)
    {
        Assert.Equal(new ZoneTileRef(tileset, localId), ZoneAssets.SplitGid(gid, TwoTilesets, MapPath));
    }

    [Theory]
    [InlineData(0x80000000u)]
    [InlineData(0x40000000u)]
    [InlineData(0x20000000u)]
    [InlineData(0x10000000u)]
    [InlineData(0xF0000000u)]
    public void SplitGid_IgnoresFlipBits(uint flags)
    {
        Assert.Equal(new ZoneTileRef(1, 2), ZoneAssets.SplitGid(13u | flags, TwoTilesets, MapPath));
    }

    [Fact]
    public void SplitGid_OrderOfTilesetsDoesNotMatter()
    {
        var reversed = new[] { TwoTilesets[1], TwoTilesets[0] };

        Assert.Equal(new ZoneTileRef(0, 1), ZoneAssets.SplitGid(12, reversed, MapPath));
        Assert.Equal(new ZoneTileRef(1, 3), ZoneAssets.SplitGid(4, reversed, MapPath));
    }

    [Fact]
    public void SplitGid_WithoutTileset_IsClearError()
    {
        var ex = Assert.Throws<ZoneFormatException>(() => ZoneAssets.SplitGid(3, Array.Empty<ZoneTilesetRef>(), MapPath));

        Assert.Contains(MapPath, ex.Message);
        Assert.Contains("GID 3", ex.Message);
    }

    [Fact]
    public void SplitGid_BelowFirstGid_IsClearError()
    {
        var tilesets = new[] { new ZoneTilesetRef(5, "../tilesets/a.tsj") };

        var ex = Assert.Throws<ZoneFormatException>(() => ZoneAssets.SplitGid(4, tilesets, MapPath));

        Assert.Contains("GID 4", ex.Message);
    }
}
