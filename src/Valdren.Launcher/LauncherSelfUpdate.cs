using Valdren.Launcher.Core;
using Valdren.Launcher.Core.Update;
using Velopack;
using Velopack.Sources;

namespace Valdren.Launcher;

/// <summary>
/// Atualização do próprio launcher pelo Velopack. Só roda quando o app foi
/// instalado pelo Velopack e o <c>launcherAtualizacaoUrl</c> é <c>https://</c>:
/// com <c>dotnet run</c> ou URL vazia, não faz nada. Qualquer falha vira um
/// aviso e nunca trava a janela.
/// </summary>
internal static class LauncherSelfUpdate
{
    /// <summary>Aviso mostrado quando a atualização do launcher falha.</summary>
    public const string FailedText = "Não foi possível atualizar o launcher";

    /// <summary>
    /// Procura, baixa e aplica a atualização do launcher. Se houver versão
    /// nova, o app reinicia já atualizado.
    /// </summary>
    /// <param name="config">Configuração do app.</param>
    /// <param name="onStatus">Recebe os textos de status (chamado fora da thread da interface).</param>
    /// <param name="cancellationToken">Cancela a busca e o download.</param>
    /// <returns>Aviso a mostrar, ou nulo se não houve problema.</returns>
    public static async Task<string?> RunAsync(LauncherConfig config, Action<string> onStatus, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(onStatus);

        if (!config.LauncherUpdateEnabled)
        {
            return null;
        }

        try
        {
            var manager = new UpdateManager(CreateSource(config.LauncherUpdateUrl));
            if (!manager.IsInstalled)
            {
                return null;
            }

            var update = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (update is null)
            {
                return null;
            }

            onStatus(UpdateTexts.UpdatingLauncher);
            await manager.DownloadUpdatesAsync(update, null, cancellationToken).ConfigureAwait(false);
            manager.ApplyUpdatesAndRestart(update.TargetFullRelease);
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception)
        {
            // Qualquer falha do Velopack vira aviso: o launcher segue com a versão instalada.
            return FailedText;
        }
    }

    /// <summary>
    /// Fonte do Velopack: repositório do GitHub (Releases) quando a URL é de
    /// <c>github.com</c>; senão, URL simples com o feed publicado pelo <c>vpk</c>.
    /// </summary>
    private static IUpdateSource CreateSource(string url)
    {
        var uri = new Uri(url);
        return string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase)
            ? new GithubSource(url, accessToken: null, prerelease: false)
            : new SimpleWebSource(url);
    }
}
