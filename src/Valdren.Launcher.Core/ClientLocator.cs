using System.Diagnostics;
using System.Text.Json;
using Valdren.Shared;

namespace Valdren.Launcher.Core;

/// <summary>Sistema para o qual o caminho do cliente é montado.</summary>
public enum ClientPlatform
{
    /// <summary>Sistema sem cliente exportado; o cliente nunca é encontrado.</summary>
    Unsupported,

    /// <summary>Windows: <c>Valdren.exe</c>.</summary>
    Windows,

    /// <summary>macOS: <c>Valdren.app</c>.</summary>
    MacOS,
}

/// <summary>
/// Localiza, confere a versão e inicia o cliente instalado na pasta do jogo.
/// O caminho é montado só a partir da pasta escolhida pelo usuário, e o
/// cliente é iniciado sem argumentos.
/// </summary>
public static class ClientLocator
{
    /// <summary>Executável do cliente no Windows.</summary>
    public const string WindowsExecutable = "Valdren.exe";

    /// <summary>Pacote do cliente no macOS.</summary>
    public const string MacBundle = "Valdren.app";

    /// <summary>
    /// Arquivo opcional na pasta do jogo com a versão do protocolo do cliente
    /// (<c>{"protocolo": N}</c>), gerado pela ferramenta <c>tools/Valdren.Publish</c>.
    /// </summary>
    public const string VersionFileName = "valdren-versao.json";

    /// <summary>Sistema atual.</summary>
    public static ClientPlatform CurrentPlatform =>
        OperatingSystem.IsWindows() ? ClientPlatform.Windows
        : OperatingSystem.IsMacOS() ? ClientPlatform.MacOS
        : ClientPlatform.Unsupported;

    /// <summary>
    /// Caminho do cliente dentro da pasta do jogo (<c>Valdren.exe</c> no
    /// Windows, <c>Valdren.app</c> no macOS); nulo em sistema sem cliente ou
    /// com a pasta vazia.
    /// </summary>
    public static string? ClientPath(string? gameFolder, ClientPlatform platform)
    {
        if (string.IsNullOrWhiteSpace(gameFolder))
        {
            return null;
        }

        return platform switch
        {
            ClientPlatform.Windows => Path.Combine(gameFolder, WindowsExecutable),
            ClientPlatform.MacOS => Path.Combine(gameFolder, MacBundle),
            _ => null,
        };
    }

    /// <summary>Diz se o cliente existe na pasta do jogo.</summary>
    public static bool ClientExists(string? gameFolder, ClientPlatform platform)
    {
        var path = ClientPath(gameFolder, platform);
        return platform switch
        {
            ClientPlatform.Windows => path is not null && File.Exists(path),
            ClientPlatform.MacOS => path is not null && Directory.Exists(path),
            _ => false,
        };
    }

    /// <summary>
    /// Versão de protocolo do cliente instalado. Na etapa 1 o launcher vai no
    /// mesmo pacote do cliente, compilado do mesmo commit, então vale o
    /// <see cref="Protocol.Version"/> da <c>Valdren.Shared</c>; um
    /// <see cref="VersionFileName"/> válido na pasta do jogo vale no lugar.
    /// </summary>
    public static int InstalledProtocolVersion(string? gameFolder)
    {
        if (string.IsNullOrWhiteSpace(gameFolder))
        {
            return Protocol.Version;
        }

        var path = Path.Combine(gameFolder, VersionFileName);
        try
        {
            if (!File.Exists(path))
            {
                return Protocol.Version;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("protocolo", out var value)
                && value.ValueKind == JsonValueKind.Number
                && value.TryGetInt32(out var version)
                && version > 0)
            {
                return version;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Arquivo ilegível: vale a versão do próprio launcher.
        }

        return Protocol.Version;
    }

    /// <summary>
    /// Inicia o cliente com a pasta do jogo como diretório de trabalho, sem
    /// argumentos e sem passar pelo shell. No macOS, roda o executável de
    /// dentro do pacote (<c>Valdren.app/Contents/MacOS/Valdren</c>).
    /// </summary>
    /// <returns><c>false</c> se o cliente não existe ou não pôde ser iniciado.</returns>
    public static bool Launch(string? gameFolder, ClientPlatform platform)
    {
        if (!ClientExists(gameFolder, platform))
        {
            return false;
        }

        var path = ClientPath(gameFolder, platform)!;
        var executable = platform == ClientPlatform.MacOS
            ? Path.Combine(path, "Contents", "MacOS", "Valdren")
            : path;

        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            WorkingDirectory = gameFolder!,
        };

        try
        {
            using var process = Process.Start(startInfo);
            return process is not null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return false;
        }
    }
}
