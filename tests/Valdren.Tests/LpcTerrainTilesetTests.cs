using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// O tileset de terreno LPC (<c>data/tilesets/lpc-terreno.tsj</c>, #138) e o mapa
/// dos blocos de transição (<c>lpc-terreno-blocos.json</c>) que o gerador de zonas usa:
/// o leitor de tileset aceita o arquivo, todo tile citado existe, os blocos que bloqueiam
/// passagem têm a propriedade <c>colide</c> e todo terreno tem um conjunto Wang no Tiled.
/// </summary>
public class LpcTerrainTilesetTests
{
    private static string TilesetsDir => Path.Combine(RepoPaths.Root, "data", "tilesets");

    private static JsonDocument Load(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(TilesetsDir, name)));

    [Fact]
    public void Tileset_IsAcceptedByTheReader()
    {
        var tileset = TsjTilesetReader.ReadFile(Path.Combine(TilesetsDir, "lpc-terreno.tsj"));

        Assert.Equal(1024, tileset.TileCount);
        Assert.Equal(32, tileset.Columns);
        Assert.True(File.Exists(Path.Combine(TilesetsDir, "lpc-terreno.png")));
    }

    [Fact]
    public void EveryBlockTile_IsInsideTheTileset()
    {
        using var blocks = Load("lpc-terreno-blocos.json");
        var problems = new List<string>();
        foreach (var block in blocks.RootElement.GetProperty("blocos").EnumerateArray())
        {
            var name = block.GetProperty("nome").GetString();
            foreach (var tile in block.GetProperty("tiles").EnumerateObject())
            {
                var ids = tile.Value.ValueKind == JsonValueKind.Array
                    ? tile.Value.EnumerateArray().Select(v => v.GetInt32())
                    : [tile.Value.GetInt32()];
                problems.AddRange(ids.Where(id => id is < 0 or >= 1024).Select(id => $"{name}.{tile.Name} = {id}"));
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void BlockingBlocks_HaveTheCollisionProperty()
    {
        using var tileset = Load("lpc-terreno.tsj");
        using var blocks = Load("lpc-terreno-blocos.json");
        var colliding = tileset.RootElement.GetProperty("tiles").EnumerateArray()
            .Where(t => t.GetProperty("properties").EnumerateArray()
                .Any(p => p.GetProperty("name").GetString() == "colide" && p.GetProperty("value").GetBoolean()))
            .Select(t => t.GetProperty("id").GetInt32())
            .ToHashSet();

        var missing = new List<string>();
        foreach (var block in blocks.RootElement.GetProperty("blocos").EnumerateArray())
        {
            var miolo = block.GetProperty("tiles").GetProperty("miolo").GetInt32();
            var expected = block.GetProperty("colide").GetBoolean();
            if (colliding.Contains(miolo) != expected)
            {
                missing.Add($"{block.GetProperty("nome").GetString()}: miolo {miolo}, colide esperado {expected}");
            }
        }

        Assert.Empty(missing);
        Assert.DoesNotContain(blocks.RootElement.GetProperty("tileVazio").GetInt32(), colliding);
    }

    [Fact]
    public void EveryBlock_HasAWangSet()
    {
        using var tileset = Load("lpc-terreno.tsj");
        using var blocks = Load("lpc-terreno-blocos.json");
        var wangNames = tileset.RootElement.GetProperty("wangsets").EnumerateArray()
            .Select(w => w.GetProperty("name").GetString())
            .ToHashSet();

        var names = blocks.RootElement.GetProperty("blocos").EnumerateArray()
            .Select(b => b.GetProperty("nome").GetString());

        Assert.All(names, n => Assert.Contains(n, wangNames));
    }
}
