using System.Text.Json;

namespace Valdren.ZoneGen;

/// <summary>Papel de uma célula dentro de um terreno, pela regra de transição.</summary>
public enum TileRole
{
    /// <summary>Sem peça válida (padrão que o bloco não desenha).</summary>
    None,
    CornerTopLeft,
    CornerTopRight,
    CornerBottomLeft,
    CornerBottomRight,
    EdgeTop,
    EdgeBottom,
    EdgeLeft,
    EdgeRight,
    InnerMissingTopLeft,
    InnerMissingTopRight,
    InnerMissingBottomLeft,
    InnerMissingBottomRight,
    Center,
}

/// <summary>Um bloco de transição do tileset, com o id local de cada papel.</summary>
/// <param name="Name">Nome do bloco (<c>terra</c>, <c>areia</c>...).</param>
/// <param name="Opaque">O bloco desenha o próprio fundo (como o <c>agua_na_grama</c>).</param>
/// <param name="Collides">Os tiles do bloco têm <c>colide</c> no tileset.</param>
/// <param name="Roles">Id local do tile de cada papel (sem <see cref="TileRole.None"/>).</param>
/// <param name="Variations">Variações do miolo, na ordem do arquivo.</param>
public sealed record TerrainBlock(
    string Name,
    bool Opaque,
    bool Collides,
    IReadOnlyDictionary<TileRole, int> Roles,
    IReadOnlyList<int> Variations)
{
    /// <summary>
    /// As variações são peças diferentes do miolo (nos blocos de água a única
    /// "variação" é o próprio miolo, e só ele é usado).
    /// </summary>
    public bool HasRealVariations => Variations.Any(v => v != Roles[TileRole.Center]);
}

/// <summary>
/// Blocos de <c>data/tilesets/lpc-terreno-blocos.json</c>: papéis, variações,
/// opaco e colide, mais o tile vazio e a grama base.
/// </summary>
public sealed class TerrainBlocks
{
    /// <summary>Chave de cada papel no objeto <c>tiles</c> de um bloco.</summary>
    public static readonly IReadOnlyList<(string Key, TileRole Role)> RoleKeys = new[]
    {
        ("canto_sup_esq", TileRole.CornerTopLeft),
        ("borda_sup", TileRole.EdgeTop),
        ("canto_sup_dir", TileRole.CornerTopRight),
        ("borda_esq", TileRole.EdgeLeft),
        ("miolo", TileRole.Center),
        ("borda_dir", TileRole.EdgeRight),
        ("canto_inf_esq", TileRole.CornerBottomLeft),
        ("borda_inf", TileRole.EdgeBottom),
        ("canto_inf_dir", TileRole.CornerBottomRight),
        ("interno_falta_inf_dir", TileRole.InnerMissingBottomRight),
        ("interno_falta_inf_esq", TileRole.InnerMissingBottomLeft),
        ("interno_falta_sup_dir", TileRole.InnerMissingTopRight),
        ("interno_falta_sup_esq", TileRole.InnerMissingTopLeft),
    };

    private readonly List<TerrainBlock> _blocks;

    private TerrainBlocks(string tileset, int emptyTile, IReadOnlyList<int> grassBase, List<TerrainBlock> blocks)
    {
        Tileset = tileset;
        EmptyTile = emptyTile;
        GrassBase = grassBase;
        _blocks = blocks;
    }

    /// <summary>Nome do tileset a que os ids se referem (<c>lpc-terreno.tsj</c>).</summary>
    public string Tileset { get; }

    /// <summary>Id local do tile transparente.</summary>
    public int EmptyTile { get; }

    /// <summary>Ids locais da grama base, escolhidos por ruído no <c>chao</c>.</summary>
    public IReadOnlyList<int> GrassBase { get; }

    /// <summary>Blocos na ordem do arquivo.</summary>
    public IReadOnlyList<TerrainBlock> Blocks => _blocks;

    /// <summary>Procura um bloco pelo nome; <c>null</c> se não existe.</summary>
    public TerrainBlock? Find(string name) => _blocks.Find(b => b.Name == name);

    /// <summary>Lê o arquivo de blocos.</summary>
    /// <param name="json">Conteúdo do arquivo.</param>
    /// <param name="file">Caminho citado nas mensagens de erro.</param>
    /// <exception cref="ConfigException">Arquivo fora do formato esperado.</exception>
    public static TerrainBlocks Parse(string json, string file)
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
            var reader = new JsonFields(file);
            reader.RequireObject(root, "o arquivo");
            var tileset = reader.RequireString(root, "tileset", "tileset");
            var empty = reader.RequireInt(root, "tileVazio", "tileVazio", 0);
            var grass = reader.RequireIntList(root, "gramaBase", "gramaBase", 1);

            var blocks = new List<TerrainBlock>();
            var list = reader.RequireArray(root, "blocos", "blocos");
            var index = 0;
            foreach (var item in list.EnumerateArray())
            {
                var where = $"blocos[{index}]";
                reader.RequireObject(item, where);
                var name = reader.RequireString(item, "nome", $"{where}.nome");
                var opaque = reader.RequireBool(item, "opaco", $"{where}.opaco");
                var collides = reader.RequireBool(item, "colide", $"{where}.colide");
                var tiles = reader.RequireProperty(item, "tiles", $"{where}.tiles");
                reader.RequireObject(tiles, $"{where}.tiles");
                var roles = new Dictionary<TileRole, int>();
                foreach (var (key, role) in RoleKeys)
                {
                    roles[role] = reader.RequireInt(tiles, key, $"{where}.tiles.{key}", 0);
                }

                var variations = reader.RequireIntList(tiles, "variacoes", $"{where}.tiles.variacoes", 1);
                if (blocks.Exists(b => b.Name == name))
                {
                    throw new ConfigException(file, $"o campo '{where}.nome' repete o bloco '{name}'.");
                }

                blocks.Add(new TerrainBlock(name, opaque, collides, roles, variations));
                index++;
            }

            return new TerrainBlocks(tileset, empty, grass, blocks);
        }
    }
}
