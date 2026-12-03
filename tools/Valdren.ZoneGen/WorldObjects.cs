using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.ZoneGen;

/// <summary>
/// Os tilesets do gerador, sempre nesta ordem, com os <c>firstgid</c> fixos,
/// e a conversão entre GID e tile. Os três primeiros (LPC de 32 colunas)
/// entram em todo mapa gerado; os três da vila de madeira (16 colunas) só
/// entram quando algum tile deles é usado, sempre com o mesmo <c>firstgid</c>.
/// </summary>
public static class GeneratedTilesets
{
    /// <summary>Tamanho do tile, em pixels.</summary>
    public const int TileSize = 32;

    /// <summary>Quantos tilesets, a partir do primeiro, entram em todo mapa gerado.</summary>
    public const int AlwaysListed = 3;

    /// <summary>Arquivos dos tilesets, em <c>data/tilesets/</c>.</summary>
    public static readonly IReadOnlyList<string> Files = new[]
    {
        "lpc-terreno.tsj", "lpc-construcoes.tsj", "lpc-objetos-diversos.tsj",
        "lpc-vila-cercas.tsj", "lpc-vila-decoracoes.tsj", "lpc-casas.tsj",
    };

    /// <summary><c>firstgid</c> de cada tileset no mapa gerado.</summary>
    public static readonly IReadOnlyList<int> FirstGids = new[] { 1, 1025, 2049, 3073, 3585, 4609 };

    /// <summary>Colunas do atlas de cada tileset, conferidas ao carregar os <c>.tsj</c>.</summary>
    public static readonly IReadOnlyList<int> Columns = new[] { 32, 32, 32, 16, 16, 16 };

    /// <summary>GID do tile <paramref name="localId"/> do tileset <paramref name="index"/>.</summary>
    public static uint Gid(int index, int localId) => (uint)(FirstGids[index] + localId);

    /// <summary>Tileset e id local de um GID não vazio, sem bits de espelhamento.</summary>
    public static (int Index, int LocalId) Split(uint gid)
    {
        var clean = (int)(gid & ZoneAssets.GidMask);
        for (var i = FirstGids.Count - 1; i >= 0; i--)
        {
            if (clean >= FirstGids[i])
            {
                return (i, clean - FirstGids[i]);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(gid));
    }

    /// <summary>
    /// Grade combinada, como o <see cref="ZoneCollision"/> monta no servidor:
    /// a camada <c>colisao</c> e os tiles com <c>colide</c> das camadas de desenho.
    /// </summary>
    public static Mask Blocked(int width, int height, IReadOnlyList<ZoneTileset> tilesets, uint[] collision, params uint[][] layers)
    {
        var blocked = new Mask(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = (y * width) + x;
                var value = collision[i] != 0;
                for (var k = 0; k < layers.Length && !value; k++)
                {
                    var gid = layers[k][i];
                    if (gid != 0)
                    {
                        var (index, local) = Split(gid);
                        value = tilesets[index].Collides(local);
                    }
                }

                blocked[x, y] = value;
            }
        }

        return blocked;
    }
}

/// <summary>Célula de um objeto: deslocamento, tile, se é da base e se vai na camada <c>acima</c>.</summary>
public sealed record ObjectCell(int Dx, int Dy, int LocalId, uint Gid, bool IsBase, bool Above);

/// <summary>Objeto do catálogo <c>lpc-objetos.json</c>.</summary>
/// <param name="Name">Nome do objeto.</param>
/// <param name="TilesetIndex">Índice do tileset em <see cref="GeneratedTilesets.Files"/>.</param>
/// <param name="LicenseChecked">Valor de <c>licencaConferida</c>.</param>
/// <param name="OnGrid">Região (x, y, w, h) alinhada à grade de 32 px.</param>
/// <param name="Cells">Células, em ordem de linha (vazio fora da grade).</param>
public sealed record WorldObject(string Name, int TilesetIndex, bool LicenseChecked, bool OnGrid, IReadOnlyList<ObjectCell> Cells)
{
    /// <summary>O gerador pode usar o objeto: licença conferida e região na grade.</summary>
    public bool Usable => LicenseChecked && OnGrid;

    /// <summary>Tem células da base.</summary>
    public bool HasBase => Cells.Any(c => c.IsBase);

    /// <summary>Âncora: a primeira célula da base em ordem de linha.</summary>
    public ObjectCell Anchor => Cells.First(c => c.IsBase);
}

/// <summary>
/// Catálogo de objetos do mundo (<c>data/tilesets/lpc-objetos.json</c>),
/// convertido em células de tile.
/// </summary>
public sealed class WorldObjectCatalog
{
    private readonly List<WorldObject> _objects;

    private WorldObjectCatalog(List<WorldObject> objects)
    {
        _objects = objects;
    }

    /// <summary>Objetos na ordem do arquivo.</summary>
    public IReadOnlyList<WorldObject> Objects => _objects;

    /// <summary>Procura um objeto pelo nome; <c>null</c> se não existe.</summary>
    public WorldObject? Find(string name) => _objects.Find(o => o.Name == name);

    /// <summary>
    /// Motivo de um objeto não poder entrar numa lista de vegetação, ou
    /// <c>null</c> se pode.
    /// </summary>
    public string? ProblemForVegetation(string name)
    {
        var obj = Find(name);
        if (obj is null)
        {
            return "que não existe em lpc-objetos.json.";
        }

        if (!obj.LicenseChecked)
        {
            return "que tem 'licencaConferida' igual a false em lpc-objetos.json; o gerador não usa objeto com licença não conferida.";
        }

        if (!obj.OnGrid)
        {
            return "cuja região (x, y, w, h) em lpc-objetos.json não está alinhada à grade de 32 px; o gerador não usa esse objeto.";
        }

        if (!obj.HasBase)
        {
            return "que não tem 'base' em lpc-objetos.json; o gerador ancora cada objeto numa célula da base.";
        }

        return null;
    }

    /// <summary>
    /// Células da base sem <c>colide</c> nos tilesets: uma mensagem por
    /// célula, para os objetos informados (ou todos os utilizáveis com base).
    /// </summary>
    public IReadOnlyList<string> MissingCollides(IReadOnlyList<ZoneTileset> tilesets, IEnumerable<string>? names = null)
    {
        var problems = new List<string>();
        var selected = names is null
            ? _objects.Where(o => o.Usable && o.HasBase)
            : names.Select(n => Find(n)).Where(o => o is not null).Select(o => o!);
        foreach (var obj in selected)
        {
            foreach (var cell in obj.Cells.Where(c => c.IsBase))
            {
                if (!tilesets[obj.TilesetIndex].Collides(cell.LocalId))
                {
                    problems.Add($"o objeto '{obj.Name}' tem a célula da base no tile {cell.LocalId} de '{GeneratedTilesets.Files[obj.TilesetIndex]}' sem a propriedade 'colide'.");
                }
            }
        }

        return problems;
    }

    /// <summary>Lê o catálogo.</summary>
    /// <exception cref="ConfigException">Arquivo fora do formato esperado.</exception>
    public static WorldObjectCatalog Parse(string json, string file)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new ConfigException(file, $"JSON inválido: {ex.Message}");
        }

        using (document)
        {
            var root = document.RootElement;
            var f = new JsonFields(file);
            f.RequireObject(root, "o arquivo");
            var tilesets = f.RequireProperty(root, "tilesets", "tilesets");
            f.RequireObject(tilesets, "tilesets");

            var objects = new List<WorldObject>();
            var i = 0;
            foreach (var item in f.RequireArray(root, "objetos", "objetos").EnumerateArray())
            {
                var where = $"objetos[{i++}]";
                f.RequireObject(item, where);
                var name = f.RequireString(item, "nome", $"{where}.nome");
                var key = f.RequireString(item, "tileset", $"{where}.tileset");
                var tilesetFile = f.OptionalString(tilesets, key, $"tilesets.{key}")
                    ?? throw new ConfigException(file, $"o campo '{where}.tileset' é '{key}', que não está em 'tilesets'.");
                var index = IndexOf(GeneratedTilesets.Files, tilesetFile);
                if (index < 0)
                {
                    throw new ConfigException(file, $"o campo 'tilesets.{key}' é '{tilesetFile}', que não é um dos tilesets do gerador ({string.Join(", ", GeneratedTilesets.Files)}).");
                }

                var x = f.RequireInt(item, "x", $"{where}.x", 0);
                var y = f.RequireInt(item, "y", $"{where}.y", 0);
                var w = f.RequireInt(item, "w", $"{where}.w", 1);
                var h = f.RequireInt(item, "h", $"{where}.h", 1);
                var baseRect = ReadRect(f, item, "base", $"{where}.base");
                var aboveRect = ReadRect(f, item, "acima", $"{where}.acima");
                var license = f.RequireBool(item, "licencaConferida", $"{where}.licencaConferida");
                var onGrid = x % GeneratedTilesets.TileSize == 0 && y % GeneratedTilesets.TileSize == 0
                    && w % GeneratedTilesets.TileSize == 0 && h % GeneratedTilesets.TileSize == 0;
                var cells = onGrid
                    ? CellsOf(index, x, y, w, h, baseRect, aboveRect)
                    : new List<ObjectCell>();
                if (objects.Exists(o => o.Name == name))
                {
                    throw new ConfigException(file, $"o campo '{where}.nome' repete o objeto '{name}'.");
                }

                objects.Add(new WorldObject(name, index, license, onGrid, cells));
            }

            return new WorldObjectCatalog(objects);
        }
    }

    /// <summary>
    /// Células do objeto: é da base se a interseção com <c>base</c> cobre pelo
    /// menos metade da célula; vai para <c>acima</c> se está inteira dentro de
    /// <c>acima</c> e não é da base; senão, para <c>objetos</c>.
    /// </summary>
    private static List<ObjectCell> CellsOf(int index, int x, int y, int w, int h, Rect? baseRect, Rect? aboveRect)
    {
        const int Tile = GeneratedTilesets.TileSize;
        var cells = new List<ObjectCell>();
        for (var row = 0; row < h / Tile; row++)
        {
            for (var col = 0; col < w / Tile; col++)
            {
                var cx = col * Tile;
                var cy = row * Tile;
                var isBase = false;
                if (baseRect is { } b)
                {
                    var ix = Math.Max(0, Math.Min(cx + Tile, b.X + b.W) - Math.Max(cx, b.X));
                    var iy = Math.Max(0, Math.Min(cy + Tile, b.Y + b.H) - Math.Max(cy, b.Y));
                    isBase = ix * iy >= Tile * Tile / 2;
                }

                var above = !isBase && aboveRect is { } a
                    && cx >= a.X && cx + Tile <= a.X + a.W && cy >= a.Y && cy + Tile <= a.Y + a.H;
                var local = (((y / Tile) + row) * GeneratedTilesets.Columns[index]) + (x / Tile) + col;
                cells.Add(new ObjectCell(col, row, local, GeneratedTilesets.Gid(index, local), isBase, above));
            }
        }

        return cells;
    }

    private static Rect? ReadRect(JsonFields f, JsonElement item, string field, string where)
    {
        if (!item.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        f.RequireObject(value, where);
        return new Rect(
            f.RequireInt(value, "x", $"{where}.x", 0),
            f.RequireInt(value, "y", $"{where}.y", 0),
            f.RequireInt(value, "w", $"{where}.w", 1),
            f.RequireInt(value, "h", $"{where}.h", 1));
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] == value)
            {
                return i;
            }
        }

        return -1;
    }

    private readonly record struct Rect(int X, int Y, int W, int H);
}
