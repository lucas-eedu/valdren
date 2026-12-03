using System.Text.Json;
using System.Text.RegularExpressions;
using Valdren.Shared.World;

namespace Valdren.ZoneGen;

/// <summary>Um tileset da lista do gerador.</summary>
/// <param name="File">Nome do arquivo em <c>data/tilesets/</c>.</param>
/// <param name="FirstGid"><c>firstgid</c> do tileset no mapa gerado.</param>
/// <param name="Columns">Colunas do atlas, conferidas ao carregar o <c>.tsj</c>.</param>
/// <param name="Always">Entra em todo mapa gerado; senão, só quando algum tile dele é usado.</param>
public sealed record GeneratorTileset(string File, int FirstGid, int Columns, bool Always);

/// <summary>
/// Lista dos tilesets do gerador, lida de <c>data/tilesets/gerador.json</c>,
/// na ordem do arquivo (com <c>firstgid</c> estritamente crescente), e a
/// conversão entre GID e tile. Imutável: cada carregamento cria uma instância.
/// </summary>
public sealed partial class GeneratorTilesets
{
    private readonly List<GeneratorTileset> _items;

    private GeneratorTilesets(string path, List<GeneratorTileset> items)
    {
        Path = path;
        _items = items;
    }

    /// <summary>Arquivo de onde a lista foi lida, citado nas mensagens.</summary>
    public string Path { get; }

    /// <summary>Os tilesets, na ordem do arquivo.</summary>
    public IReadOnlyList<GeneratorTileset> Items => _items;

    /// <summary>Quantos tilesets a lista tem.</summary>
    public int Count => _items.Count;

    /// <summary>Os nomes dos arquivos, separados por vírgula, para as mensagens.</summary>
    public string FileNames => string.Join(", ", _items.Select(t => t.File));

    /// <summary>Caminho de <c>gerador.json</c> numa raiz do repositório.</summary>
    public static string PathIn(string root) => System.IO.Path.Combine(root, "data", "tilesets", "gerador.json");

    /// <summary>Lê <c>data/tilesets/gerador.json</c> da raiz.</summary>
    /// <exception cref="IOException">Arquivo ausente ou ilegível.</exception>
    /// <exception cref="ConfigException">Lista fora do formato.</exception>
    public static GeneratorTilesets Load(string root)
    {
        var path = PathIn(root);
        string text;
        try
        {
            text = System.IO.File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Não foi possível ler '{path}': {ex.Message}", ex);
        }

        return Parse(text, path);
    }

    /// <summary>Lê o texto de <c>gerador.json</c>.</summary>
    /// <exception cref="ConfigException">Lista fora do formato.</exception>
    public static GeneratorTilesets Parse(string json, string file)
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
            var items = new List<GeneratorTileset>();
            var i = 0;
            foreach (var item in f.RequireArray(root, "tilesets", "tilesets").EnumerateArray())
            {
                var where = $"tilesets[{i}]";
                f.RequireObject(item, where);
                var name = f.RequireString(item, "arquivo", $"{where}.arquivo");
                if (!FileName().IsMatch(name))
                {
                    throw new ConfigException(file, $"o campo '{where}.arquivo' é '{name}', fora do formato (só o nome do arquivo, com minúsculas, algarismos e hífen, terminado em .tsj).");
                }

                var repeated = items.FindIndex(t => t.File == name);
                if (repeated >= 0)
                {
                    throw new ConfigException(file, $"o campo '{where}.arquivo' repete '{name}', já listado em 'tilesets[{repeated}]'.");
                }

                var firstGid = f.RequireInt(item, "firstgid", $"{where}.firstgid", 1);
                if (i == 0 && firstGid != 1)
                {
                    throw new ConfigException(file, $"o campo '{where}.firstgid' é {firstGid}, mas o primeiro tileset precisa ter firstgid 1.");
                }

                if (i > 0 && firstGid <= items[i - 1].FirstGid)
                {
                    throw new ConfigException(file, $"o campo '{where}.firstgid' é {firstGid}, que não é maior que o firstgid {items[i - 1].FirstGid} de 'tilesets[{i - 1}]'.");
                }

                var columns = f.RequireInt(item, "colunas", $"{where}.colunas", 1);
                var always = f.RequireBool(item, "sempre", $"{where}.sempre");
                items.Add(new GeneratorTileset(name, firstGid, columns, always));
                i++;
            }

            if (items.Count == 0)
            {
                throw new ConfigException(file, "a lista 'tilesets' está vazia; o gerador precisa de pelo menos um tileset.");
            }

            return new GeneratorTilesets(file, items);
        }
    }

    /// <summary>Índice do tileset pelo nome do arquivo, ou -1.</summary>
    public int IndexOf(string file) => _items.FindIndex(t => t.File == file);

    /// <summary>GID do tile <paramref name="localId"/> do tileset <paramref name="index"/>.</summary>
    public uint Gid(int index, int localId) => (uint)(_items[index].FirstGid + localId);

    /// <summary>Tileset e id local de um GID não vazio, sem bits de espelhamento.</summary>
    public (int Index, int LocalId) Split(uint gid)
    {
        var clean = (int)(gid & ZoneAssets.GidMask);
        for (var i = _items.Count - 1; i >= 0; i--)
        {
            if (clean >= _items[i].FirstGid)
            {
                return (i, clean - _items[i].FirstGid);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(gid));
    }

    [GeneratedRegex("^[a-z0-9-]+\\.tsj\\z")]
    private static partial Regex FileName();
}
