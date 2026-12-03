namespace Valdren.Launcher.Core.Update;

/// <summary>O que a atualização precisa fazer na pasta do jogo.</summary>
/// <param name="ToDownload">Arquivos do manifesto remoto ausentes ou diferentes na pasta.</param>
/// <param name="ToDelete">Caminhos instalados antes pelo launcher que saíram do manifesto remoto.</param>
public sealed record UpdatePlan(IReadOnlyList<ManifestFile> ToDownload, IReadOnlyList<string> ToDelete)
{
    /// <summary>Nada a baixar nem a apagar.</summary>
    public bool IsEmpty => ToDownload.Count == 0 && ToDelete.Count == 0;

    /// <summary>Soma dos tamanhos a baixar.</summary>
    public long DownloadBytes => ToDownload.Sum(file => file.Size);
}

/// <summary>
/// Compara o manifesto remoto com a pasta do jogo. Um arquivo é baixado se
/// falta, ou se o tamanho ou o SHA-256 diferem. Um arquivo fora do manifesto
/// remoto só é apagado se estava no manifesto local anterior: o que o jogador
/// pôs na pasta (capturas, por exemplo) nunca é apagado.
/// </summary>
public static class UpdatePlanner
{
    /// <summary>Monta o plano de atualização.</summary>
    /// <param name="remote">Manifesto remoto, já validado.</param>
    /// <param name="local">Manifesto local anterior; nulo se não houver.</param>
    /// <param name="gameFolder">Pasta do jogo.</param>
    /// <param name="cancellationToken">Cancela a conferência dos arquivos.</param>
    public static UpdatePlan Plan(ClientManifest remote, ClientManifest? local, string gameFolder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(remote);
        ArgumentException.ThrowIfNullOrWhiteSpace(gameFolder);

        var toDownload = new List<ManifestFile>();
        foreach (var file in remote.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Matches(file, FullPath(gameFolder, file.Path)))
            {
                toDownload.Add(file);
            }
        }

        var toDelete = new List<string>();
        if (local is not null)
        {
            var remotePaths = new HashSet<string>(remote.Files.Select(file => file.Path), StringComparer.OrdinalIgnoreCase);
            foreach (var file in local.Files)
            {
                if (!remotePaths.Contains(file.Path) && File.Exists(FullPath(gameFolder, file.Path)))
                {
                    toDelete.Add(file.Path);
                }
            }
        }

        return new UpdatePlan(toDownload, toDelete);
    }

    /// <summary>
    /// Caminho completo de um caminho do manifesto dentro da pasta do jogo.
    /// Por defesa extra, recusa (com <see cref="IOException"/>) o caminho que,
    /// depois de resolvido, ficaria fora da pasta.
    /// </summary>
    public static string FullPath(string gameFolder, string manifestPath)
    {
        var root = Path.GetFullPath(gameFolder);
        var full = Path.GetFullPath(Path.Combine(root, manifestPath.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || full.Length == prefix.Length)
        {
            throw new IOException($"caminho fora da pasta do jogo: {manifestPath}");
        }

        return full;
    }

    private static bool Matches(ManifestFile file, string fullPath)
    {
        try
        {
            var info = new FileInfo(fullPath);
            if (!info.Exists || info.Length != file.Size)
            {
                return false;
            }

            return string.Equals(ManifestBuilder.Sha256Hex(fullPath), file.Sha256, StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Arquivo ilegível: baixa de novo.
            return false;
        }
    }
}
