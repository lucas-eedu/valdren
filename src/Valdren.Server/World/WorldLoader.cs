using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Network;
using Valdren.Shared.Data;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Carrega todas as zonas de uma pasta (<c>data/zones/</c>) e monta o
/// <see cref="GameWorld"/>. Fica fora do <c>Program.cs</c> para ser testado
/// sem subir o servidor.
/// </summary>
public static class WorldLoader
{
    /// <summary>
    /// Lê cada <c>.tmj</c> da pasta numa <see cref="Zone"/> própria (id = nome
    /// do arquivo sem extensão), todas com o mesmo alocador de ids, e cria o
    /// mundo com a zona inicial indicada. Lê também os tilesets <c>.tsj</c> de
    /// cada mapa (a pasta-mãe de <paramref name="zonesDir"/> faz o papel de
    /// <c>data/</c>) e soma à grade os tiles com <c>colide</c>
    /// (<see cref="ZoneCollision"/>) antes de conferir entrada e pontos.
    /// </summary>
    /// <param name="zonesDir">Pasta das zonas (<c>data/zones/</c>), com os tilesets em <c>../tilesets/</c>.</param>
    /// <param name="startZoneId">Id da zona inicial; precisa existir e ter entrada livre.</param>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="gameData">Dados do jogo, para resolver os pontos <c>monstro</c> e <c>npc</c> dos mapas.</param>
    /// <param name="options">Valores do movimento; padrão <see cref="ZoneOptions"/> (provisórios).</param>
    /// <param name="log">Registro das saídas inativas; padrão <see cref="Console.Out"/>.</param>
    /// <param name="world">O mundo montado; <c>null</c> em caso de erro.</param>
    /// <param name="error">Mensagem em português para o console; <c>null</c> com sucesso.</param>
    /// <returns>
    /// <c>false</c> se a pasta não existe, um arquivo tem id fora de
    /// <c>^[a-z0-9-]+$</c>, um mapa é inválido ou não pôde ser lido, um tileset
    /// do mapa falta, não pôde ser lido ou é inválido, um GID das camadas de
    /// desenho não cabe nos tilesets, um ponto
    /// <c>monstro</c> não confere com os dados (id inexistente, nível fora da
    /// faixa, tile bloqueado ou zona segura), um ponto <c>npc</c> não confere
    /// (id inexistente em <c>data/npcs.json</c>, tile bloqueado ou dentro de
    /// saída), um ponto <c>coleta</c> não confere (item inexistente ou que
    /// não é de missão, tile bloqueado ou dentro de saída), um ponto
    /// <c>local</c> repete o id de outro (em qualquer zona), um objetivo
    /// <c>ir_ate</c> não tem ponto <c>local</c> em nenhuma zona, ou a zona
    /// inicial falta, não tem ponto <c>entrada</c> ou tem a entrada bloqueada.
    /// </returns>
    public static bool TryLoadDirectory(
        string zonesDir,
        string startZoneId,
        IClock clock,
        ISessionControl sessions,
        GameData gameData,
        ZoneOptions? options,
        TextWriter? log,
        [NotNullWhen(true)] out GameWorld? world,
        [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(zonesDir);
        ArgumentNullException.ThrowIfNull(startZoneId);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(gameData);

        world = null;

        if (!Directory.Exists(zonesDir))
        {
            error = $"A pasta de zonas '{zonesDir}' não existe.";
            return false;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(zonesDir)
                .Where(f => string.Equals(Path.GetExtension(f), ZoneAssets.ZoneExtension, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error = $"Não foi possível listar a pasta de zonas '{zonesDir}': {ex.Message}";
            return false;
        }

        // A pasta-mãe de zonesDir faz o papel de data/: os tilesets ficam em <data>/tilesets/.
        var dataDir = Path.GetDirectoryName(Path.GetFullPath(zonesDir)) ?? zonesDir;
        var textCache = new Dictionary<string, string>(StringComparer.Ordinal);

        var maps = new List<(string Id, string Path, ZoneMap Map)>();
        foreach (var path in files)
        {
            var id = Path.GetFileNameWithoutExtension(path);
            if (!ZoneAssets.IsValidZoneId(id) || Path.GetExtension(path) != ZoneAssets.ZoneExtension)
            {
                error =
                    $"O arquivo de zona '{path}' tem nome fora do formato: use só letras minúsculas sem acento, " +
                    $"algarismos e hífen, com a extensão '{ZoneAssets.ZoneExtension}'.";
                return false;
            }

            ZoneMap map;
            try
            {
                map = TmjZoneReader.ReadFile(path);
            }
            catch (ZoneFormatException ex)
            {
                error = $"O mapa da zona '{id}' é inválido. {ex.Message}";
                return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = $"Não foi possível ler o mapa da zona '{id}' ('{path}'): {ex.Message}";
                return false;
            }

            // Tilesets da zona, para somar à grade os tiles com 'colide'.
            var mapPath = ZoneAssets.ZoneResourcePath(id);
            string? tilesetPath = null;
            try
            {
                var tilesets = ZoneTilesetLoader.LoadAll(map, mapPath, logical =>
                {
                    tilesetPath = logical;
                    return ReadDataText(dataDir, logical, textCache);
                });
                tilesetPath = null;
                map = ZoneCollision.Apply(map, tilesets, mapPath);
            }
            catch (ZoneFormatException ex)
            {
                error = $"O mapa da zona '{id}' é inválido. {ex.Message}";
                return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error =
                    $"Não foi possível ler o tileset '{tilesetPath}' da zona '{id}' " +
                    $"('{PhysicalPath(dataDir, tilesetPath ?? ZoneAssets.DataRoot)}'): {ex.Message}";
                return false;
            }

            maps.Add((id, path, map));
        }

        var start = maps.FirstOrDefault(m => m.Id == startZoneId);
        if (start.Map is null)
        {
            error = $"A zona inicial '{startZoneId}' não foi encontrada na pasta '{zonesDir}'.";
            return false;
        }

        var startEntry = start.Map.Points.FirstOrDefault(p => p.Type == ZonePointType.Entry);
        if (startEntry is null)
        {
            error =
                $"O mapa da zona inicial '{start.Path}' não tem ponto de entrada " +
                "(ponto com 'tipo' igual a 'entrada' na camada 'pontos').";
            return false;
        }

        if (start.Map.Grid.IsBlocked(startEntry.X, startEntry.Y))
        {
            error =
                $"O ponto de entrada ({startEntry.X}, {startEntry.Y}) do mapa da zona inicial " +
                $"'{start.Path}' está num tile bloqueado.";
            return false;
        }

        if (QuestLocalProblem(maps.Select(m => (m.Id, m.Map)), gameData) is { } localProblem)
        {
            error = localProblem;
            return false;
        }

        var ids = new EntityIdAllocator();
        var zones = new List<Zone>();
        foreach (var (id, _, map) in maps)
        {
            try
            {
                zones.Add(Zone.FromMap(id, map, clock, sessions, options, ids, gameData: gameData));
            }
            catch (ArgumentException ex)
            {
                error = $"O mapa da zona '{id}' é inválido. {ex.Message}";
                return false;
            }
        }

        world = new GameWorld(zones, startZoneId, log);
        error = null;
        return true;
    }

    /// <summary>
    /// Lê o texto do caminho lógico (começando em <c>data/</c>), com cache por
    /// caminho entre as zonas.
    /// </summary>
    private static string ReadDataText(string dataDir, string logicalPath, Dictionary<string, string> cache)
    {
        if (!cache.TryGetValue(logicalPath, out var text))
        {
            text = File.ReadAllText(PhysicalPath(dataDir, logicalPath));
            cache[logicalPath] = text;
        }

        return text;
    }

    /// <summary>
    /// Caminho físico do caminho lógico <c>data/…</c>: troca o <c>data</c> do
    /// começo pela pasta <paramref name="dataDir"/>.
    /// </summary>
    private static string PhysicalPath(string dataDir, string logicalPath)
    {
        var parts = logicalPath.Split('/');
        return Path.Combine([dataDir, .. parts.Skip(1)]);
    }

    /// <summary>
    /// Confere os pontos <c>local</c> de todas as zonas contra as missões:
    /// id de <c>local</c> único no mundo inteiro e todo objetivo <c>ir_ate</c>
    /// de <c>data/quests.json</c> com um ponto <c>local</c> em alguma zona.
    /// </summary>
    /// <param name="maps">Zonas lidas (id e mapa), na ordem de carga.</param>
    /// <param name="gameData">Dados do jogo (as missões).</param>
    /// <returns>A mensagem em português do primeiro problema; <c>null</c> sem problema.</returns>
    public static string? QuestLocalProblem(IEnumerable<(string ZoneId, ZoneMap Map)> maps, GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(maps);
        ArgumentNullException.ThrowIfNull(gameData);

        var seen = new Dictionary<string, (string ZoneId, int X, int Y)>(StringComparer.Ordinal);
        foreach (var (zoneId, map) in maps)
        {
            foreach (var point in map.Points)
            {
                if (point.Type != ZonePointType.Local || point.Id is not { } id)
                {
                    continue;
                }

                if (seen.TryGetValue(id, out var first))
                {
                    return
                        $"O mapa da zona '{zoneId}' é inválido. O ponto local '{id}' no tile ({point.X}, {point.Y}) " +
                        $"repete o id do ponto local da zona '{first.ZoneId}' no tile ({first.X}, {first.Y}); " +
                        "ids de local são únicos no mundo.";
                }

                seen[id] = (zoneId, point.X, point.Y);
            }
        }

        foreach (var quest in gameData.Quests)
        {
            foreach (var objective in quest.Objectives)
            {
                if (objective.Type == QuestObjectiveType.GoTo
                    && objective.LocalId is { } localId
                    && !seen.ContainsKey(localId))
                {
                    return
                        $"A missão '{quest.Id}' de data/quests.json tem um objetivo ir_ate para o local '{localId}', " +
                        "que não existe em nenhuma zona carregada (ponto 'local' na camada 'pontos').";
                }
            }
        }

        return null;
    }
}
