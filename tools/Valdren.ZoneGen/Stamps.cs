using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.ZoneGen;

/// <summary>
/// Carimbo: trecho de mapa feito à mão no Tiled (<c>.tmj</c>), com os GIDs já
/// remapeados para os tilesets do mapa gerado.
/// </summary>
/// <param name="Name">Nome do carimbo (arquivo sem extensão).</param>
/// <param name="Path">Arquivo lido, citado nas mensagens.</param>
/// <param name="Width">Largura, em tiles.</param>
/// <param name="Height">Altura, em tiles.</param>
/// <param name="Layers">Camadas lidas, por nome (só as de <see cref="Stamp.LayerNames"/>).</param>
public sealed record Stamp(string Name, string Path, int Width, int Height, IReadOnlyDictionary<string, uint[]> Layers)
{
    /// <summary>Camadas lidas de um carimbo, na ordem da colagem; <c>chao</c> é obrigatória.</summary>
    public static readonly IReadOnlyList<string> LayerNames = new[] { "chao", "chao_2", "decoracao", "objetos", "acima", "colisao" };

    /// <summary>GID da camada na célula, ou 0 (camada ausente conta como vazia).</summary>
    public uint Get(string layer, int x, int y) =>
        Layers.TryGetValue(layer, out var tiles) ? tiles[(y * Width) + x] : 0;
}

/// <summary>Leitura e validação de carimbos.</summary>
public static class Stamps
{
    /// <summary>
    /// Lê o carimbo <paramref name="name"/> da pasta. Recusa (código 2) arquivo
    /// ausente, mapa fora do formato, tileset que não é um dos tilesets do
    /// gerador (<see cref="GeneratedTilesets.Files"/>) e GID com espelhamento.
    /// </summary>
    /// <exception cref="ConfigException">Carimbo ausente ou inválido (cita o arquivo do carimbo).</exception>
    public static Stamp Load(string folder, string name, IReadOnlyList<ZoneTileset> tilesets)
    {
        var path = System.IO.Path.Combine(folder, name + ".tmj");
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException(path, $"não foi possível ler o carimbo '{name}' (a pasta de carimbos é '{folder}'; use --carimbos para trocá-la): {ex.Message}");
        }

        return Parse(text, path, name, tilesets);
    }

    /// <summary>Lê o texto de um carimbo.</summary>
    /// <exception cref="ConfigException">Carimbo inválido.</exception>
    public static Stamp Parse(string json, string path, string name, IReadOnlyList<ZoneTileset> tilesets)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new ConfigException(path, $"JSON inválido: {ex.Message}");
        }

        using (document)
        {
            var root = document.RootElement;
            var f = new JsonFields(path);
            f.RequireObject(root, "o arquivo");
            if (f.RequireString(root, "orientation", "orientation") != "orthogonal")
            {
                throw new ConfigException(path, "o campo 'orientation' precisa ser 'orthogonal'.");
            }

            if (f.RequireBool(root, "infinite", "infinite"))
            {
                throw new ConfigException(path, "o campo 'infinite' precisa ser false (carimbo finito).");
            }

            f.RequireInt(root, "tilewidth", "tilewidth", GeneratedTilesets.TileSize, GeneratedTilesets.TileSize);
            f.RequireInt(root, "tileheight", "tileheight", GeneratedTilesets.TileSize, GeneratedTilesets.TileSize);
            var width = f.RequireInt(root, "width", "width", 1, 1024);
            var height = f.RequireInt(root, "height", "height", 1, 1024);

            // Tilesets do carimbo: firstgid e índice no mapa gerado, pelo nome do arquivo.
            var refs = new List<(int FirstGid, int Index)>();
            var i = 0;
            foreach (var item in f.RequireArray(root, "tilesets", "tilesets").EnumerateArray())
            {
                var where = $"tilesets[{i++}]";
                f.RequireObject(item, where);
                var firstGid = f.RequireInt(item, "firstgid", $"{where}.firstgid", 1);
                var source = f.OptionalString(item, "source", $"{where}.source")
                    ?? throw new ConfigException(path, $"o campo '{where}' é um tileset embutido; use um dos tilesets externos do gerador em data/tilesets/ ({string.Join(", ", GeneratedTilesets.Files)}).");
                var fileName = source[(Math.Max(source.LastIndexOf('/'), source.LastIndexOf('\\')) + 1)..];
                var index = -1;
                for (var k = 0; k < GeneratedTilesets.Files.Count; k++)
                {
                    if (GeneratedTilesets.Files[k] == fileName)
                    {
                        index = k;
                    }
                }

                if (index < 0)
                {
                    throw new ConfigException(path, $"o campo '{where}.source' é '{source}', que não é um dos tilesets do gerador em data/tilesets/ ({string.Join(", ", GeneratedTilesets.Files)}).");
                }

                refs.Add((firstGid, index));
            }

            refs.Sort((a, b) => a.FirstGid.CompareTo(b.FirstGid));

            var layers = new Dictionary<string, uint[]>();
            i = 0;
            foreach (var layer in f.RequireArray(root, "layers", "layers").EnumerateArray())
            {
                var where = $"layers[{i++}]";
                f.RequireObject(layer, where);
                var layerName = f.OptionalString(layer, "name", $"{where}.name");
                if (layerName is null || !Stamp.LayerNames.Contains(layerName))
                {
                    continue;
                }

                if (f.OptionalString(layer, "type", $"{where}.type") != "tilelayer")
                {
                    throw new ConfigException(path, $"a camada '{layerName}' precisa ser uma camada de tiles.");
                }

                if (layers.ContainsKey(layerName))
                {
                    throw new ConfigException(path, $"a camada '{layerName}' aparece mais de uma vez.");
                }

                var encoding = f.OptionalString(layer, "encoding", $"{where}.encoding");
                if (encoding is not (null or "csv"))
                {
                    throw new ConfigException(path, $"a camada '{layerName}' usa a codificação '{encoding}'; salve o carimbo com as camadas em CSV.");
                }

                var data = f.RequireArray(layer, "data", $"{where}.data");
                if (data.GetArrayLength() != width * height)
                {
                    throw new ConfigException(path, $"a camada '{layerName}' tem {data.GetArrayLength()} tiles, mas o carimbo tem {width}×{height}.");
                }

                var tiles = new uint[width * height];
                var cell = 0;
                foreach (var value in data.EnumerateArray())
                {
                    if (value.ValueKind != JsonValueKind.Number || !value.TryGetUInt32(out var gid))
                    {
                        throw new ConfigException(path, $"a camada '{layerName}' tem um valor que não é GID na posição {cell}.");
                    }

                    var x = cell % width;
                    var y = cell / width;
                    if (gid != 0)
                    {
                        if ((gid & ZoneAssets.FlipFlagsMask) != 0)
                        {
                            throw new ConfigException(path, $"o tile ({x}, {y}) da camada '{layerName}' está espelhado ou girado; o cliente não desenha tiles espelhados, use o tile sem espelhamento.");
                        }

                        tiles[cell] = Remap(gid, refs, tilesets, path, layerName, x, y);
                    }

                    cell++;
                }

                layers[layerName] = tiles;
            }

            if (!layers.ContainsKey("chao"))
            {
                throw new ConfigException(path, "falta a camada de tiles 'chao'.");
            }

            return new Stamp(name, path, width, height, layers);
        }
    }

    private static uint Remap(uint gid, List<(int FirstGid, int Index)> refs, IReadOnlyList<ZoneTileset> tilesets, string path, string layer, int x, int y)
    {
        for (var k = refs.Count - 1; k >= 0; k--)
        {
            if (gid >= refs[k].FirstGid)
            {
                var local = (int)gid - refs[k].FirstGid;
                var index = refs[k].Index;
                if (local >= tilesets[index].TileCount)
                {
                    throw new ConfigException(path, $"o tile ({x}, {y}) da camada '{layer}' usa o GID {gid}, fora do tileset '{GeneratedTilesets.Files[index]}'.");
                }

                return GeneratedTilesets.Gid(index, local);
            }
        }

        throw new ConfigException(path, $"o tile ({x}, {y}) da camada '{layer}' usa o GID {gid}, que não pertence a nenhum tileset do carimbo.");
    }
}
