using System.IO.Compression;
using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Confere as zonas dos Campos de Tharn entre si e o rascunho provisório que
/// sobrou (Granjas Queimadas, gerado por <c>tools/gerar-zonas-rascunho.cs</c>,
/// com o tileset provisório), copiados de <c>data/</c> para a saída dos testes.
/// A Vila de Tharn (desde a #146), os Pastos do Moinho (desde a #147), o Vau
/// do Tharn (desde a #148), as Colinas do Vigia (desde a #149) e a Orla da Mata
/// (desde a #151) vêm do gerador v2 e entram aqui só nos testes entre zonas
/// (saídas casadas, chegada livre, saídas livres, colisão desenhada e zona
/// segura); os testes
/// específicos da Vila ficam em
/// <see cref="VilaDeTharnZoneTests"/>, e os dos Pastos, do Vau, das Colinas, das
/// Granjas e da Orla em <see cref="PastosDoMoinhoZoneTests"/>,
/// <see cref="VauDoTharnZoneTests"/>, <see cref="ColinasDoVigiaZoneTests"/>,
/// <see cref="GranjasQueimadasZoneTests"/> e <see cref="OrlaDaMataZoneTests"/>.
/// </summary>
public class TharnDraftZonesTests
{
    private const string Vila = "vila-de-tharn";
    private const string Pastos = "pastos-do-moinho";
    private const string Vau = "vau-do-tharn";
    private const string Colinas = "colinas-do-vigia";
    private const string Granjas = "granjas-queimadas";
    private const string Orla = "orla-da-mata";
    private const int ZoneSize = 160;

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    private static string ZonePath(string name) => Path.Combine(ZonesDir, name + ".tmj");

    /// <summary>
    /// Zona com a colisão da camada <c>colisao</c> somada à dos tiles com
    /// <c>colide</c>, como o servidor carrega (no rascunho, o tileset provisório
    /// não tem <c>colide</c> e a grade não muda).
    /// </summary>
    private static ZoneMap Load(string name) => VilaDeTharnZoneTests.LoadCombined(name);

    private static ZoneExit ExitTo(ZoneMap map, string zone) =>
        Assert.Single(map.Exits, e => e.DestinationZone == zone);

    [Theory]
    [InlineData(Granjas)]
    public void Zone_LoadsWith160x160Grid(string name)
    {
        var map = Load(name);

        Assert.Equal(ZoneSize, map.Grid.Width);
        Assert.Equal(ZoneSize, map.Grid.Height);
    }

    [Theory]
    [InlineData(Vila, true)]
    [InlineData(Pastos, false)]
    [InlineData(Vau, false)]
    [InlineData(Colinas, false)]
    [InlineData(Granjas, false)]
    [InlineData(Orla, false)]
    public void OnlyVila_IsSafeZone(string name, bool expected)
    {
        Assert.Equal(expected, Load(name).IsSafe);
    }

    [Theory]
    [InlineData(Granjas)]
    public void Zone_UsesProvisionalTilesetAndIsMarkedProvisional(string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(ZonePath(name)));
        var root = document.RootElement;

        var tileset = Assert.Single(root.GetProperty("tilesets").EnumerateArray());
        Assert.Equal(1, tileset.GetProperty("firstgid").GetInt32());
        Assert.Equal("../tilesets/provisorio.tsj", tileset.GetProperty("source").GetString());

        var provisional = Assert.Single(
            root.GetProperty("properties").EnumerateArray(),
            p => p.GetProperty("name").GetString() == "provisorio");
        Assert.Equal("bool", provisional.GetProperty("type").GetString());
        Assert.True(provisional.GetProperty("value").GetBoolean());

        foreach (var layer in root.GetProperty("layers").EnumerateArray())
        {
            Assert.False(layer.TryGetProperty("encoding", out _));
            Assert.False(layer.TryGetProperty("compression", out _));
        }
    }

    [Theory]
    [InlineData(Granjas)]
    public void DrawnGids_AllExistInProvisionalTileset(string name)
    {
        var mapPath = $"data/zones/{name}.tmj";
        var map = Load(name);
        var tileset = Assert.Single(map.Tilesets);
        var tilesetPath = ZoneAssets.ResolveRelativePath(mapPath, tileset.Source);
        Assert.Equal("data/tilesets/provisorio.tsj", tilesetPath);
        var provisional = TsjTilesetReader.ReadFile(Path.Combine(AppContext.BaseDirectory, tilesetPath));
        Assert.Equal("data/tilesets/provisorio.png", ZoneAssets.ResolveRelativePath(tilesetPath, provisional.Image));

        foreach (var layer in new[] { map.Ground, map.Decoration })
        {
            for (var y = 0; y < layer.Height; y++)
            {
                for (var x = 0; x < layer.Width; x++)
                {
                    var tile = ZoneAssets.SplitGid(layer.GetGid(x, y), map.Tilesets, mapPath);
                    if (tile is { } found)
                    {
                        Assert.True(
                            provisional.Contains(found.LocalId),
                            $"Tile ({x}, {y}) de '{name}' usa o id local {found.LocalId}, fora do tileset provisório.");
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    [InlineData(Vau)]
    [InlineData(Colinas)]
    [InlineData(Granjas)]
    [InlineData(Orla)]
    public void BlockedTiles_AllHaveSomethingDrawn(string name)
    {
        var map = Load(name);

        for (var y = 0; y < map.Grid.Height; y++)
        {
            for (var x = 0; x < map.Grid.Width; x++)
            {
                if (map.Grid.IsBlocked(x, y))
                {
                    Assert.True(
                        map.Ground.GetGid(x, y) != 0 || map.Decoration.GetGid(x, y) != 0,
                        $"Tile ({x}, {y}) de '{name}' bloqueia, mas não tem nada desenhado em 'chao' nem em 'decoracao'.");
                }
            }
        }
    }

    [Fact]
    public void TilesetPng_Is224x32()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "tilesets", "provisorio.png"));

        Assert.True(bytes.Length > 24);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
        Assert.Equal("IHDR"u8.ToArray(), bytes[12..16]);
        Assert.Equal(224, ReadBigEndian(bytes, 16));
        Assert.Equal(32, ReadBigEndian(bytes, 20));
    }

    /// <summary>
    /// O tileset provisório (usado pelas Granjas) continua com os
    /// sete tiles, o de árvore no fim, e os nomes e cores de antes. Veio de
    /// <c>OrlaDaMataZoneTests</c> quando a Orla passou ao gerador v2 (#151).
    /// </summary>
    [Fact]
    public void Tileset_HasSevenTiles_TheSeventhIsArvore_AndTheOthersKeepNamesAndColors()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataDir, "tilesets", "provisorio.tsj")));
        var root = document.RootElement;
        Assert.Equal(7, root.GetProperty("tilecount").GetInt32());
        Assert.Equal(224, root.GetProperty("imagewidth").GetInt32());

        var names = root.GetProperty("tiles").EnumerateArray()
            .Select(t => t.GetProperty("properties").EnumerateArray()
                .Single(p => p.GetProperty("name").GetString() == "nome").GetProperty("value").GetString())
            .ToArray();
        Assert.Equal(new[] { "grama", "terra", "agua", "parede", "madeira", "agua-rasa", "arvore" }, names);

        var row = FirstPngRow(File.ReadAllBytes(Path.Combine(dataDir, "tilesets", "provisorio.png")));
        byte[][] colors =
        [
            [0x4A, 0x7A, 0x3A],
            [0x8A, 0x6A, 0x40],
            [0x3A, 0x6E, 0xA8],
            [0x6E, 0x6E, 0x6E],
            [0x7A, 0x4E, 0x2A],
            [0x7A, 0xB4, 0xD8],
            [0x2A, 0x4A, 0x2A],
        ];
        for (var i = 0; i < colors.Length; i++)
        {
            var offset = 1 + (i * 32 + 16) * 3;
            Assert.Equal(colors[i], row[offset..(offset + 3)]);
        }
    }

    /// <summary>
    /// Destino de cada saída da zona e se ela tem a propriedade
    /// <c>reservada</c> = true, lidos direto do <c>.tmj</c>.
    /// </summary>
    internal static Dictionary<string, bool> ReservedByDestination(string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(ZonePath(name)));
        var saidas = Assert.Single(
            document.RootElement.GetProperty("layers").EnumerateArray(),
            l => l.GetProperty("name").GetString() == "saidas");

        var result = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var exit in saidas.GetProperty("objects").EnumerateArray())
        {
            var properties = exit.GetProperty("properties").EnumerateArray().ToList();
            var zone = properties.Single(p => p.GetProperty("name").GetString() == "destino_zona")
                .GetProperty("value").GetString()!;
            var reserved = properties.SingleOrDefault(p => p.GetProperty("name").GetString() == "reservada");
            result.Add(zone, reserved.ValueKind == JsonValueKind.Object
                && reserved.GetProperty("type").GetString() == "bool"
                && reserved.GetProperty("value").GetBoolean());
        }

        return result;
    }

    [Theory]
    [InlineData(Vila, Pastos)]
    [InlineData(Pastos, Vila)]
    [InlineData(Pastos, Vau)]
    [InlineData(Vau, Pastos)]
    [InlineData(Vau, Colinas)]
    [InlineData(Colinas, Vau)]
    [InlineData(Vau, Granjas)]
    [InlineData(Granjas, Vau)]
    [InlineData(Colinas, Granjas)]
    [InlineData(Granjas, Colinas)]
    [InlineData(Colinas, Orla)]
    [InlineData(Orla, Colinas)]
    [InlineData(Granjas, Orla)]
    [InlineData(Orla, Granjas)]
    public void ExitDestination_IsFreeInsideTargetAndInFrontOfReturnExit(string from, string to)
    {
        var exit = ExitTo(Load(from), to);
        var target = Load(to);

        Assert.InRange(exit.DestinationX, 0, target.Grid.Width - 1);
        Assert.InRange(exit.DestinationY, 0, target.Grid.Height - 1);
        Assert.False(target.Grid.IsBlocked(exit.DestinationX, exit.DestinationY));

        var back = ExitTo(target, from);
        if (back.Y == 0)
        {
            Assert.InRange(exit.DestinationX, back.X, back.X + back.Width - 1);
            Assert.True(exit.DestinationY > back.Y + back.Height - 1);
        }
        else if (back.Y + back.Height == target.Grid.Height)
        {
            Assert.InRange(exit.DestinationX, back.X, back.X + back.Width - 1);
            Assert.True(exit.DestinationY < back.Y);
        }
        else if (back.X == 0)
        {
            Assert.InRange(exit.DestinationY, back.Y, back.Y + back.Height - 1);
            Assert.True(exit.DestinationX > back.X + back.Width - 1);
        }
        else if (back.X + back.Width == target.Grid.Width)
        {
            Assert.InRange(exit.DestinationY, back.Y, back.Y + back.Height - 1);
            Assert.True(exit.DestinationX < back.X);
        }
        else
        {
            Assert.Fail($"A saída de '{to}' para '{from}' não fica em nenhuma borda.");
        }
    }

    [Theory]
    [InlineData(Vila, Pastos)]
    [InlineData(Pastos, Vila)]
    [InlineData(Pastos, Vau)]
    [InlineData(Vau, Pastos)]
    [InlineData(Vau, Colinas)]
    [InlineData(Colinas, Vau)]
    [InlineData(Vau, Granjas)]
    [InlineData(Granjas, Vau)]
    [InlineData(Colinas, Granjas)]
    [InlineData(Granjas, Colinas)]
    [InlineData(Colinas, Orla)]
    [InlineData(Orla, Colinas)]
    [InlineData(Granjas, Orla)]
    [InlineData(Orla, Granjas)]
    public void ExitDestination_IsAtLeastTwoTilesFromEveryTargetExit(string from, string to)
    {
        var exit = ExitTo(Load(from), to);
        var target = Load(to);

        foreach (var other in target.Exits)
        {
            Assert.True(
                ChebyshevToRect(exit.DestinationX, exit.DestinationY, other) >= 2,
                $"Destino ({exit.DestinationX}, {exit.DestinationY}) em '{to}' está a menos de 2 tiles da saída para '{other.DestinationZone}'.");
        }
    }

    [Theory]
    [InlineData(Vila)]
    [InlineData(Pastos)]
    [InlineData(Vau)]
    [InlineData(Colinas)]
    [InlineData(Granjas)]
    [InlineData(Orla)]
    public void ExitTiles_AreFree(string name)
    {
        var map = Load(name);

        foreach (var exit in map.Exits)
        {
            for (var y = exit.Y; y < exit.Y + exit.Height; y++)
            {
                for (var x = exit.X; x < exit.X + exit.Width; x++)
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"Tile ({x}, {y}) da saída para '{exit.DestinationZone}' está bloqueado.");
                }
            }
        }
    }

    private static int ReadBigEndian(byte[] bytes, int offset) =>
        (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];

    /// <summary>
    /// Primeira linha de pixels do PNG (byte de filtro seguido de RGB), lida dos
    /// blocos IDAT descompactados.
    /// </summary>
    private static byte[] FirstPngRow(byte[] png)
    {
        using var idat = new MemoryStream();
        var offset = 8;
        var width = 0;
        while (offset < png.Length)
        {
            var length = ReadBigEndian(png, offset);
            var type = System.Text.Encoding.ASCII.GetString(png, offset + 4, 4);
            if (type == "IHDR")
            {
                width = ReadBigEndian(png, offset + 8);
            }
            else if (type == "IDAT")
            {
                idat.Write(png, offset + 8, length);
            }

            offset += 12 + length;
        }

        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        var row = new byte[1 + width * 3];
        zlib.ReadExactly(row);
        return row;
    }

    private static int ChebyshevToRect(int x, int y, ZoneExit rect)
    {
        var dx = Math.Max(Math.Max(rect.X - x, 0), x - (rect.X + rect.Width - 1));
        var dy = Math.Max(Math.Max(rect.Y - y, 0), y - (rect.Y + rect.Height - 1));
        return Math.Max(dx, dy);
    }
}
