using System.Text;
using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.ZoneGen;

/// <summary>Ponto de entrada do gerador de zonas v2.</summary>
public static class Program
{
    /// <summary>Roda o gerador com os argumentos da linha de comando.</summary>
    public static int Main(string[] args) => ZoneGenCli.Run(args, Console.Out, Console.Error);
}

/// <summary>Dados lidos para gerar uma zona.</summary>
/// <param name="Terrain">Parâmetros de <c>terreno.json</c>.</param>
/// <param name="Blocks">Blocos de transição.</param>
/// <param name="Zone">Configuração da zona.</param>
/// <param name="Objects">Catálogo de objetos do mundo.</param>
/// <param name="Tilesets">Os tilesets do gerador, na ordem de <see cref="GeneratedTilesets.Files"/>.</param>
/// <param name="Stamps">Carimbos citados pela zona e pelas pontes, por nome.</param>
public sealed record ZoneGenInputs(
    TerrainSettings Terrain,
    TerrainBlocks Blocks,
    ZoneConfig Zone,
    WorldObjectCatalog Objects,
    IReadOnlyList<ZoneTileset> Tilesets,
    IReadOnlyDictionary<string, Stamp> Stamps);

/// <summary>
/// Linha de comando do gerador:
/// <c>dotnet run --project tools/Valdren.ZoneGen -- &lt;raiz&gt; &lt;id&gt; [--config &lt;arquivo .json&gt;] [--saida &lt;arquivo .tmj&gt;] [--carimbos &lt;pasta&gt;]</c>.
/// Códigos de saída: 0 ok, 1 erro de leitura ou gravação, 2 uso errado ou
/// configuração inválida, 3 recusa por zona ajustada à mão.
/// </summary>
public static class ZoneGenCli
{
    /// <summary>Tudo certo.</summary>
    public const int ExitOk = 0;

    /// <summary>Erro de leitura ou gravação.</summary>
    public const int ExitIo = 1;

    /// <summary>Uso errado ou configuração inválida.</summary>
    public const int ExitConfig = 2;

    /// <summary>Recusa: o arquivo de saída é uma zona ajustada à mão.</summary>
    public const int ExitAdjusted = 3;

    private const string Usage =
        "Uso: dotnet run --project tools/Valdren.ZoneGen -- <raiz do repositório> <id da zona> [--config <arquivo .json>] [--saida <arquivo .tmj>] [--carimbos <pasta>]\n"
        + "  --carimbos: pasta dos carimbos .tmj (padrão <raiz>/tools/carimbos); só é lida quando a zona cita carimbos ou pontes.";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Roda o gerador e devolve o código de saída.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (!TryParseArgs(args, out var root, out var id, out var configPath, out var outputPath, out var stampsPath, out var problem))
        {
            error.WriteLine(problem);
            error.WriteLine(Usage);
            return ExitConfig;
        }

        configPath ??= Path.Combine(root, "data", "geracao", "zonas", id + ".json");
        outputPath ??= Path.Combine(root, "data", "zones", id + ".tmj");

        // Modo misto: zona ajustada à mão nunca é sobrescrita.
        if (File.Exists(outputPath))
        {
            bool adjusted;
            try
            {
                adjusted = TmjWriter.IsAdjustedByHand(File.ReadAllText(outputPath));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                error.WriteLine($"Não foi possível ler o arquivo de saída já existente '{outputPath}' para conferir a marca '{TmjWriter.AdjustedProperty}': {ex.Message}");
                return ExitIo;
            }

            if (adjusted)
            {
                error.WriteLine(
                    $"Recusado: '{outputPath}' tem a propriedade '{TmjWriter.AdjustedProperty}' = true (zona ajustada à mão) e não será sobrescrito. "
                    + "Se quiser mesmo gerar de novo, apague o arquivo à mão e rode o gerador outra vez.");
                return ExitAdjusted;
            }
        }

        string json;
        IReadOnlyList<string> warnings;
        try
        {
            var inputs = Load(root, configPath, stampsPath);
            var zone = TerrainGenerator.Generate(inputs);
            json = TmjWriter.Write(zone);
            Verify(json, id, root);
            warnings = zone.Warnings;
        }
        catch (ConfigException ex)
        {
            error.WriteLine(ex.Message);
            return ExitConfig;
        }
        catch (GenerationException ex)
        {
            error.WriteLine($"Não foi possível gerar a zona '{id}' a partir de '{configPath}': {ex.Message}");
            return ExitConfig;
        }
        catch (ZoneFormatException ex)
        {
            error.WriteLine($"O mapa gerado para '{id}' não passou na releitura: {ex.Message}");
            return ExitIo;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Erro de leitura: {ex.Message}");
            return ExitIo;
        }

        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outputPath, json, Utf8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Não foi possível gravar '{outputPath}': {ex.Message}");
            return ExitIo;
        }

        foreach (var warning in warnings)
        {
            output.WriteLine(warning);
        }

        output.WriteLine($"Zona '{id}' gerada em '{outputPath}'.");
        return ExitOk;
    }

    /// <summary>
    /// Lê <c>data/tilesets/lpc-terreno-blocos.json</c>, <c>data/tilesets/lpc-objetos.json</c>,
    /// os <c>.tsj</c> do gerador, <c>data/geracao/terreno.json</c>, a configuração
    /// da zona e os carimbos citados (da pasta <paramref name="stampsFolder"/>,
    /// padrão <c>&lt;raiz&gt;/tools/carimbos</c>).
    /// </summary>
    /// <exception cref="ConfigException">Configuração inválida.</exception>
    /// <exception cref="IOException">Arquivo ausente ou ilegível.</exception>
    public static ZoneGenInputs Load(string root, string configPath, string? stampsFolder = null)
    {
        var blocksPath = Path.Combine(root, "data", "tilesets", "lpc-terreno-blocos.json");
        var objectsPath = Path.Combine(root, "data", "tilesets", "lpc-objetos.json");
        var terrainPath = Path.Combine(root, "data", "geracao", "terreno.json");
        var blocks = TerrainBlocks.Parse(ReadText(blocksPath), blocksPath);
        var objects = WorldObjectCatalog.Parse(ReadText(objectsPath), objectsPath);
        var tilesets = LoadTilesets(root);
        var terrain = ZoneGenConfig.ParseTerrain(ReadText(terrainPath), terrainPath, blocks, objects);
        var zone = ZoneGenConfig.ParseZone(ReadText(configPath), configPath, terrain, blocks, objects);

        // Toda célula da base de todo objeto que o gerador vai usar precisa de 'colide'.
        var used = zone.Vegetation.ForestObjects.Concat(zone.Vegetation.FieldObjects).Select(o => o.Name).Distinct();
        foreach (var obj in used.Select(n => objects.Find(n)!))
        {
            var missing = objects.MissingCollides(tilesets, new[] { obj.Name });
            if (missing.Count > 0)
            {
                throw new ConfigException(Path.Combine(root, "data", "tilesets", GeneratedTilesets.Files[obj.TilesetIndex]), missing[0]);
            }
        }

        var stamps = new Dictionary<string, Stamp>();
        var names = zone.Stamps.Select(s => s.File).Concat(zone.Bridges.Select(b => b.File)).ToList();
        if (names.Count > 0)
        {
            var folder = stampsFolder ?? Path.Combine(root, "tools", "carimbos");
            foreach (var name in names)
            {
                if (!stamps.ContainsKey(name))
                {
                    stamps[name] = Stamps.Load(folder, name, tilesets);
                }
            }

            ZoneGenConfig.CheckStampPlacements(zone, configPath, stamps);
        }

        return new ZoneGenInputs(terrain, blocks, zone, objects, tilesets, stamps);
    }

    /// <summary>
    /// Lê os <c>.tsj</c> do gerador (<see cref="GeneratedTilesets.Files"/>) de
    /// <c>data/tilesets/</c> e confere as colunas e que cada um cabe antes do
    /// <c>firstgid</c> do seguinte.
    /// </summary>
    /// <exception cref="ConfigException">Tileset fora do formato.</exception>
    public static IReadOnlyList<ZoneTileset> LoadTilesets(string root)
    {
        var list = new List<ZoneTileset>();
        for (var i = 0; i < GeneratedTilesets.Files.Count; i++)
        {
            var file = GeneratedTilesets.Files[i];
            var path = Path.Combine(root, "data", "tilesets", file);
            ZoneTileset tileset;
            try
            {
                tileset = TsjTilesetReader.Read(ReadText(path), path);
            }
            catch (ZoneFormatException ex)
            {
                throw new ConfigException(path, ex.Message);
            }

            if (tileset.Columns != GeneratedTilesets.Columns[i])
            {
                throw new ConfigException(path, $"o tileset '{file}' tem {tileset.Columns} colunas, mas o gerador espera {GeneratedTilesets.Columns[i]}.");
            }

            // Um .tsj que cresça não pode invadir os GIDs do tileset seguinte.
            if (i + 1 < GeneratedTilesets.FirstGids.Count
                && GeneratedTilesets.FirstGids[i] + tileset.TileCount > GeneratedTilesets.FirstGids[i + 1])
            {
                throw new ConfigException(path, $"o tileset '{file}' tem tilecount {tileset.TileCount}, que a partir do firstgid {GeneratedTilesets.FirstGids[i]} invade o firstgid {GeneratedTilesets.FirstGids[i + 1]} do tileset seguinte ('{GeneratedTilesets.Files[i + 1]}').");
            }

            list.Add(tileset);
        }

        return list;
    }

    /// <summary>
    /// Relê o mapa em memória com os componentes do servidor, sempre com o
    /// caminho lógico <c>data/zones/&lt;id&gt;.tmj</c>, e confere o alcance e
    /// os pontos. Devolve o mapa com a grade combinada.
    /// </summary>
    /// <exception cref="ZoneFormatException">O mapa não passa na releitura.</exception>
    /// <exception cref="GenerationException">Alcance ou pontos com problema.</exception>
    public static ZoneMap Verify(string json, string id, string root)
    {
        var logical = $"data/zones/{id}.tmj";
        var map = TmjZoneReader.Read(json, logical);
        var tilesets = ZoneTilesetLoader.LoadAll(map, logical, path => File.ReadAllText(Path.Combine(root, path)));
        map = ZoneCollision.Apply(map, tilesets, logical);

        foreach (var point in map.Points)
        {
            if (map.Grid.IsBlocked(point.X, point.Y))
            {
                throw new GenerationException($"o ponto '{point.Id ?? point.Type.ToString()}' no tile ({point.X}, {point.Y}) ficou bloqueado na releitura.");
            }

            if (map.Exits.Any(e => point.X >= e.X && point.X < e.X + e.Width && point.Y >= e.Y && point.Y < e.Y + e.Height))
            {
                throw new GenerationException($"o ponto '{point.Id ?? point.Type.ToString()}' no tile ({point.X}, {point.Y}) está dentro de uma saída.");
            }
        }

        var blocked = new Mask(map.Grid.Width, map.Grid.Height);
        for (var y = 0; y < map.Grid.Height; y++)
        {
            for (var x = 0; x < map.Grid.Width; x++)
            {
                blocked[x, y] = map.Grid.IsBlocked(x, y);
            }
        }

        var entry = map.Points.FirstOrDefault(p => p.Type == ZonePointType.Entry);
        IEnumerable<(int X, int Y)> origin = entry is not null
            ? new[] { (entry.X, entry.Y) }
            : CellsOf(map.Exits[0]);
        var reached = Reachability.Flood(blocked, origin);

        foreach (var exit in map.Exits)
        {
            if (!CellsOf(exit).Any(c => reached[c.X, c.Y]))
            {
                throw new GenerationException($"a saída para '{exit.DestinationZone}' em ({exit.X}, {exit.Y}) ficou inalcançável na releitura.");
            }
        }

        foreach (var point in map.Points)
        {
            if (!reached[point.X, point.Y])
            {
                throw new GenerationException($"o ponto '{point.Id ?? point.Type.ToString()}' no tile ({point.X}, {point.Y}) ficou inalcançável na releitura.");
            }
        }

        return map;
    }

    private static IEnumerable<(int X, int Y)> CellsOf(ZoneExit exit)
    {
        for (var y = exit.Y; y < exit.Y + exit.Height; y++)
        {
            for (var x = exit.X; x < exit.X + exit.Width; x++)
            {
                yield return (x, y);
            }
        }
    }

    private static string ReadText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Não foi possível ler '{path}': {ex.Message}", ex);
        }
    }

    private static bool TryParseArgs(
        string[] args,
        out string root,
        out string id,
        out string? configPath,
        out string? outputPath,
        out string? stampsPath,
        out string problem)
    {
        root = string.Empty;
        id = string.Empty;
        configPath = null;
        outputPath = null;
        stampsPath = null;
        problem = string.Empty;
        var positional = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg is "--config" or "--saida" or "--carimbos")
            {
                if (i + 1 >= args.Length || args[i + 1].Length == 0)
                {
                    problem = arg == "--carimbos" ? "Falta a pasta depois de '--carimbos'." : $"Falta o arquivo depois de '{arg}'.";
                    return false;
                }

                var current = arg switch
                {
                    "--config" => configPath,
                    "--saida" => outputPath,
                    _ => stampsPath,
                };
                if (current is not null)
                {
                    problem = $"A opção '{arg}' foi repetida.";
                    return false;
                }

                var value = args[++i];
                switch (arg)
                {
                    case "--config":
                        configPath = value;
                        break;
                    case "--saida":
                        outputPath = value;
                        break;
                    default:
                        stampsPath = value;
                        break;
                }
            }
            else if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                problem = $"Opção desconhecida '{arg}'.";
                return false;
            }
            else
            {
                positional.Add(arg);
            }
        }

        if (positional.Count != 2)
        {
            problem = "Informe a raiz do repositório e o id da zona.";
            return false;
        }

        root = positional[0];
        id = positional[1];
        if (!Directory.Exists(Path.Combine(root, "data")))
        {
            problem = $"A raiz '{root}' não tem a pasta 'data'.";
            return false;
        }

        if (!ZoneAssets.IsValidZoneId(id))
        {
            problem = $"O id da zona '{id}' está fora do formato (minúsculas, algarismos e hífen).";
            return false;
        }

        return true;
    }
}
