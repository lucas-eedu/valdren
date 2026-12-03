using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// O catálogo de objetos do mundo (<c>data/tilesets/lpc-objetos.json</c>, #139): os três
/// tilesets que ele cita são aceitos pelo leitor, cada objeto cabe na imagem do seu tileset,
/// a base e a parte de cima ficam dentro do objeto, os nomes não se repetem e todo objeto
/// sem licença conferida diz o motivo.
/// </summary>
public class LpcObjectsCatalogTests
{
    private static string TilesetsDir => Path.Combine(RepoPaths.Root, "data", "tilesets");

    private static JsonDocument Catalog() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(TilesetsDir, "lpc-objetos.json")));

    private static Dictionary<string, ZoneTileset> Tilesets(JsonDocument catalog) =>
        catalog.RootElement.GetProperty("tilesets").EnumerateObject().ToDictionary(
            p => p.Name,
            p => TsjTilesetReader.ReadFile(Path.Combine(TilesetsDir, p.Value.GetString()!)));

    [Fact]
    public void EveryTileset_IsAcceptedAndHasItsImage()
    {
        using var catalog = Catalog();
        foreach (var (_, tileset) in Tilesets(catalog))
        {
            Assert.True(File.Exists(Path.Combine(TilesetsDir, tileset.Image)), tileset.Image);
        }
    }

    [Fact]
    public void EveryObject_FitsItsImage_AndItsPartsFitTheObject()
    {
        using var catalog = Catalog();
        var tilesets = Tilesets(catalog);
        var problems = new List<string>();
        var names = new HashSet<string>();
        foreach (var o in catalog.RootElement.GetProperty("objetos").EnumerateArray())
        {
            var name = o.GetProperty("nome").GetString()!;
            if (!names.Add(name))
            {
                problems.Add($"{name}: nome repetido");
            }

            var tileset = tilesets[o.GetProperty("tileset").GetString()!];
            int x = o.GetProperty("x").GetInt32(), y = o.GetProperty("y").GetInt32();
            int w = o.GetProperty("w").GetInt32(), h = o.GetProperty("h").GetInt32();
            if (x < 0 || y < 0 || w <= 0 || h <= 0 || x + w > tileset.ImageWidth || y + h > tileset.ImageHeight)
            {
                problems.Add($"{name}: ({x}, {y}, {w}, {h}) fora da imagem {tileset.ImageWidth}×{tileset.ImageHeight}");
            }

            foreach (var part in new[] { "base", "acima" })
            {
                var r = o.GetProperty(part);
                if (r.ValueKind == JsonValueKind.Null)
                {
                    continue;
                }

                int px = r.GetProperty("x").GetInt32(), py = r.GetProperty("y").GetInt32();
                int pw = r.GetProperty("w").GetInt32(), ph = r.GetProperty("h").GetInt32();
                if (px < 0 || py < 0 || pw <= 0 || ph <= 0 || px + pw > w || py + ph > h)
                {
                    problems.Add($"{name}.{part}: ({px}, {py}, {pw}, {ph}) fora do objeto {w}×{h}");
                }
            }

            if (!o.GetProperty("licencaConferida").GetBoolean() &&
                string.IsNullOrWhiteSpace(o.GetProperty("aviso").GetString()))
            {
                problems.Add($"{name}: licença não conferida sem aviso");
            }
        }

        Assert.Empty(problems);
    }
}
