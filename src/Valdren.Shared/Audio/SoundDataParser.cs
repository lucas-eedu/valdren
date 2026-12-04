using System.Globalization;
using System.Text.Json;

namespace Valdren.Shared.Audio;

/// <summary>Resultado da leitura de <c>data/sons.json</c>: os dados, ou a lista completa de erros.</summary>
/// <param name="Data">Os dados; nulo quando há erro.</param>
/// <param name="Errors">Todos os erros encontrados; vazio quando os dados são válidos.</param>
public sealed record SoundDataResult(SoundData? Data, IReadOnlyList<string> Errors)
{
    /// <summary>Se a leitura deu certo.</summary>
    public bool Success => Data is not null && Errors.Count == 0;
}

/// <summary>
/// Lê e valida o texto de <c>data/sons.json</c> (#273). Junta todos os erros
/// em vez de parar no primeiro. Regras em <c>docs/tecnico/formato-de-dados.md</c>.
/// </summary>
public static class SoundDataParser
{
    /// <summary>Prefixo obrigatório da pasta.</summary>
    public const string FolderPrefix = "res://";

    /// <summary>Maior duração aceita para a troca suave, em segundos.</summary>
    public const double MaxCrossfadeSeconds = 10;

    /// <summary>Lê o texto JSON e devolve os dados ou os erros.</summary>
    /// <param name="json">Conteúdo de <c>data/sons.json</c>.</param>
    public static SoundDataResult Parse(string? json)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(json))
        {
            errors.Add("sons.json está vazio.");
            return new SoundDataResult(null, errors);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            errors.Add($"sons.json não é um JSON válido: {ex.Message}");
            return new SoundDataResult(null, errors);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                errors.Add("sons.json precisa ser um objeto.");
                return new SoundDataResult(null, errors);
            }

            var folder = ReadFolder(root, errors);
            var effects = ReadEffects(root, errors);
            var music = ReadNamedFiles(root, "musicas", errors);
            var ambients = ReadNamedFiles(root, "ambientes", errors);
            var zones = ReadZones(root, music, ambients, errors);
            var fallback = ReadDefault(root, music, ambients, errors);
            var bossMusic = ReadBossMusic(root, music, errors);
            var crossfade = ReadCrossfade(root, errors);

            if (errors.Count > 0 || folder is null || fallback is null || bossMusic is null)
            {
                return new SoundDataResult(null, errors);
            }

            var data = new SoundData(folder, effects, music, ambients, zones, fallback, bossMusic, crossfade);
            return new SoundDataResult(data, errors);
        }
    }

    private static string? ReadFolder(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("pasta", out var element) || element.ValueKind != JsonValueKind.String)
        {
            errors.Add("'pasta' é obrigatória e precisa ser texto.");
            return null;
        }

        var folder = element.GetString() ?? string.Empty;
        if (!folder.StartsWith(FolderPrefix, StringComparison.Ordinal) || !folder.EndsWith('/'))
        {
            errors.Add($"'pasta' ('{folder}') precisa começar com '{FolderPrefix}' e terminar com '/'.");
            return null;
        }

        return folder;
    }

    private static Dictionary<string, IReadOnlyList<string>> ReadEffects(JsonElement root, List<string> errors)
    {
        var effects = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (!root.TryGetProperty("efeitos", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            errors.Add("'efeitos' é obrigatório e precisa ser um objeto.");
            return effects;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (!SoundEvents.All.Contains(property.Name))
            {
                errors.Add($"Evento desconhecido em 'efeitos': '{property.Name}'.");
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.Array)
            {
                errors.Add($"'efeitos.{property.Name}' precisa ser uma lista de arquivos.");
                continue;
            }

            var files = new List<string>();
            foreach (var item in property.Value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String)
                {
                    errors.Add($"'efeitos.{property.Name}' tem um item que não é texto.");
                    continue;
                }

                var file = item.GetString() ?? string.Empty;
                if (CheckFile(file, oggOnly: false) is { } problem)
                {
                    errors.Add($"'efeitos.{property.Name}': {problem}");
                    continue;
                }

                files.Add(file);
            }

            effects[property.Name] = files;
        }

        foreach (var eventId in SoundEvents.All)
        {
            if (!effects.TryGetValue(eventId, out var files) || files.Count == 0)
            {
                errors.Add($"O evento '{eventId}' precisa de ao menos um arquivo em 'efeitos'.");
            }
        }

        return effects;
    }

    private static Dictionary<string, string> ReadNamedFiles(JsonElement root, string key, List<string> errors)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!root.TryGetProperty(key, out var element) || element.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"'{key}' é obrigatório e precisa ser um objeto.");
            return files;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.String)
            {
                errors.Add($"'{key}.{property.Name}' precisa ser texto.");
                continue;
            }

            var file = property.Value.GetString() ?? string.Empty;
            if (CheckFile(file, oggOnly: true) is { } problem)
            {
                errors.Add($"'{key}.{property.Name}': {problem}");
                continue;
            }

            files[property.Name] = file;
        }

        return files;
    }

    private static Dictionary<string, ZoneSound> ReadZones(
        JsonElement root, IReadOnlyDictionary<string, string> music, IReadOnlyDictionary<string, string> ambients, List<string> errors)
    {
        var zones = new Dictionary<string, ZoneSound>(StringComparer.Ordinal);
        if (!root.TryGetProperty("zonas", out var element) || element.ValueKind != JsonValueKind.Object)
        {
            errors.Add("'zonas' é obrigatório e precisa ser um objeto.");
            return zones;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (ReadZoneSound(property.Value, $"zonas.{property.Name}", music, ambients, errors) is { } zone)
            {
                zones[property.Name] = zone;
            }
        }

        return zones;
    }

    private static ZoneSound? ReadDefault(
        JsonElement root, IReadOnlyDictionary<string, string> music, IReadOnlyDictionary<string, string> ambients, List<string> errors)
    {
        if (!root.TryGetProperty("padrao", out var element))
        {
            errors.Add("'padrao' é obrigatório (música e ambiente da região para zona fora da tabela).");
            return null;
        }

        return ReadZoneSound(element, "padrao", music, ambients, errors);
    }

    private static ZoneSound? ReadZoneSound(
        JsonElement element,
        string where,
        IReadOnlyDictionary<string, string> music,
        IReadOnlyDictionary<string, string> ambients,
        List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"'{where}' precisa ser um objeto com 'musica' e 'ambiente'.");
            return null;
        }

        var valid = true;
        string? musicId = null;
        if (!element.TryGetProperty("musica", out var musicElement) || musicElement.ValueKind != JsonValueKind.String)
        {
            errors.Add($"'{where}.musica' é obrigatória e precisa ser texto.");
            valid = false;
        }
        else
        {
            musicId = musicElement.GetString() ?? string.Empty;
            if (!music.ContainsKey(musicId))
            {
                errors.Add($"'{where}.musica' ('{musicId}') não existe em 'musicas'.");
                valid = false;
            }
        }

        string? ambientId = null;
        if (element.TryGetProperty("ambiente", out var ambientElement) && ambientElement.ValueKind != JsonValueKind.Null)
        {
            if (ambientElement.ValueKind != JsonValueKind.String)
            {
                errors.Add($"'{where}.ambiente' precisa ser texto ou null.");
                valid = false;
            }
            else
            {
                ambientId = ambientElement.GetString() ?? string.Empty;
                if (!ambients.ContainsKey(ambientId))
                {
                    errors.Add($"'{where}.ambiente' ('{ambientId}') não existe em 'ambientes'.");
                    valid = false;
                }
            }
        }

        return valid && musicId is not null ? new ZoneSound(musicId, ambientId) : null;
    }

    private static string? ReadBossMusic(JsonElement root, IReadOnlyDictionary<string, string> music, List<string> errors)
    {
        if (!root.TryGetProperty("musicaDeChefe", out var element) || element.ValueKind != JsonValueKind.String)
        {
            errors.Add("'musicaDeChefe' é obrigatória e precisa ser texto.");
            return null;
        }

        var id = element.GetString() ?? string.Empty;
        if (!music.ContainsKey(id))
        {
            errors.Add($"'musicaDeChefe' ('{id}') não existe em 'musicas'.");
            return null;
        }

        return id;
    }

    private static double ReadCrossfade(JsonElement root, List<string> errors)
    {
        if (!root.TryGetProperty("crossfadeSegundos", out var element)
            || element.ValueKind != JsonValueKind.Number
            || !element.TryGetDouble(out var seconds))
        {
            errors.Add("'crossfadeSegundos' é obrigatório e precisa ser número.");
            return 0;
        }

        if (seconds <= 0 || seconds > MaxCrossfadeSeconds)
        {
            errors.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"'crossfadeSegundos' ({seconds}) precisa ser maior que 0 e no máximo {MaxCrossfadeSeconds}."));
        }

        return seconds;
    }

    /// <summary>
    /// Confere um caminho de arquivo: relativo, sem <c>..</c> nem <c>\</c>,
    /// terminando em <c>.ogg</c> (ou <c>.wav</c>, quando não é só ogg).
    /// Devolve o problema, ou <c>null</c> quando está certo.
    /// </summary>
    private static string? CheckFile(string file, bool oggOnly)
    {
        if (file.Length == 0)
        {
            return "arquivo vazio.";
        }

        if (file.StartsWith('/') || file.Contains(':', StringComparison.Ordinal))
        {
            return $"'{file}' precisa ser relativo à pasta.";
        }

        if (file.Contains('\\', StringComparison.Ordinal))
        {
            return $"'{file}' não pode ter '\\'; use '/'.";
        }

        if (file.Split('/').Contains(".."))
        {
            return $"'{file}' não pode ter '..'.";
        }

        var isOgg = file.EndsWith(".ogg", StringComparison.Ordinal);
        var isWav = file.EndsWith(".wav", StringComparison.Ordinal);
        if (oggOnly && !isOgg)
        {
            return $"'{file}' precisa ser .ogg.";
        }

        if (!isOgg && !isWav)
        {
            return $"'{file}' precisa ser .ogg ou .wav.";
        }

        return null;
    }
}
