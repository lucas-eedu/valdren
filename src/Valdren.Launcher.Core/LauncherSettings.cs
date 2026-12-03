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

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Pasta do jogo escolhida em Opções; nula usa a pasta do próprio launcher,
    /// que na etapa 1 vai no mesmo pacote do cliente.
    /// </summary>
    [JsonPropertyName("pastaDoJogo")]
    public string? GameFolder { get; set; }

    /// <summary>
    /// Pasta de dados do launcher: <c>&lt;ApplicationData&gt;/Valdren</c>, onde
    /// ficam esta configuração e a cópia salva das notícias.
    /// </summary>
    public static string DefaultDataDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Valdren");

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
