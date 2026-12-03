using System.Text.Json;
using System.Text.Json.Serialization;

namespace Valdren.Launcher.Core;

/// <summary>
/// Configuração do usuário do launcher, gravada em
/// <c>&lt;ApplicationData&gt;/Valdren/launcher.json</c>. Hoje só a pasta do jogo.
/// </summary>
public sealed class LauncherSettings
{
    /// <summary>Nome do arquivo de configuração do usuário.</summary>
    public const string FileName = "launcher.json";

    /// <summary>Nome da pasta do Valdren dentro das pastas especiais do sistema.</summary>
    public const string AppFolderName = "Valdren";

    /// <summary>Nome da pasta do jogo dentro de <c>&lt;LocalApplicationData&gt;/Valdren</c>.</summary>
    public const string GameFolderName = "jogo";

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Pasta do jogo escolhida em Opções; nula usa a pasta padrão do jogo
    /// (<see cref="DefaultGameFolder()"/>), fora da pasta do launcher, que o
    /// Velopack troca a cada atualização (#199).
    /// </summary>
    [JsonPropertyName("pastaDoJogo")]
    public string? GameFolder { get; set; }

    /// <summary>
    /// Pasta de dados do launcher: <c>&lt;ApplicationData&gt;/Valdren</c>, onde
    /// ficam esta configuração e a cópia salva das notícias.
    /// </summary>
    public static string DefaultDataDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName);

    /// <summary>
    /// Pasta padrão do jogo: <c>&lt;LocalApplicationData&gt;/Valdren/jogo</c>
    /// (Windows <c>%LOCALAPPDATA%\Valdren\jogo</c>; macOS
    /// <c>~/Library/Application Support/Valdren/jogo</c>). Nula se o sistema não
    /// tiver essa pasta especial.
    /// </summary>
    public static string? DefaultGameFolder() =>
        DefaultGameFolder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>
    /// Pasta padrão do jogo dentro de <paramref name="localApplicationData"/>;
    /// nula se o argumento for nulo, vazio ou só espaços.
    /// </summary>
    public static string? DefaultGameFolder(string? localApplicationData) =>
        string.IsNullOrWhiteSpace(localApplicationData)
            ? null
            : Path.Combine(localApplicationData, AppFolderName, GameFolderName);

    /// <summary>Pasta do jogo em uso: a escolhida em Opções ou a padrão.</summary>
    public string? ResolveGameFolder() => GameFolder ?? DefaultGameFolder();

    /// <summary>Caminho do arquivo de configuração dentro da pasta de dados.</summary>
    public static string PathIn(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataDirectory);
        return Path.Combine(dataDirectory, FileName);
    }

    /// <summary>
    /// Lê a configuração. Arquivo ausente, ilegível ou inválido devolve a
    /// configuração padrão, sem lançar.
    /// </summary>
    public static LauncherSettings Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        try
        {
            if (!File.Exists(filePath))
            {
                return new LauncherSettings();
            }

            var settings = JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(filePath));
            if (settings is null)
            {
                return new LauncherSettings();
            }

            if (string.IsNullOrWhiteSpace(settings.GameFolder))
            {
                settings.GameFolder = null;
            }

            return settings;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new LauncherSettings();
        }
    }

    /// <summary>Grava a configuração, criando a pasta se preciso.</summary>
    public void Save(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        AtomicFile.WriteAllText(filePath, JsonSerializer.Serialize(this, WriteOptions));
    }
}
