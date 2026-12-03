using System.Security.Cryptography;

namespace Valdren.Launcher.Core.Update;

/// <summary>
/// Gera o manifesto do cliente a partir de uma pasta. Usado pela ferramenta
/// de publicação (<c>tools/Valdren.Publish</c>) e pelos testes.
/// </summary>
public static class ManifestBuilder
{
    /// <summary>
    /// Lista os arquivos da pasta, em ordem estável por caminho, com tamanho e
    /// SHA-256. Ignora o <c>manifesto.json</c>, o manifesto local e a pasta de
    /// preparo na raiz da pasta.
    /// </summary>
    /// <exception cref="InvalidOperationException">Um arquivo tem nome que o manifesto não aceita.</exception>
    public static ClientManifest Build(string folder, string version, int protocol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(protocol, 0);

        var root = Path.GetFullPath(folder);
        var files = new List<ManifestFile>();
        foreach (var fullPath in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, fullPath).Replace(Path.DirectorySeparatorChar, '/');
            if (IsIgnored(relative))
            {
                continue;
            }

            if (!ClientManifest.IsSafeRelativePath(relative))
            {
                throw new InvalidOperationException($"Nome de arquivo não aceito no manifesto: {relative}");
            }

            files.Add(new ManifestFile(relative, new FileInfo(fullPath).Length, Sha256Hex(fullPath)));
        }

        files.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
        return new ClientManifest(version.Trim(), protocol, files);
    }

    /// <summary>
    /// Prepara a pasta do cliente para publicar: grava o
    /// <see cref="ClientLocator.VersionFileName"/> (<c>{"protocolo": N}</c>) e
    /// depois o <see cref="ClientManifest.FileName"/>, que já lista o arquivo de versão.
    /// </summary>
    public static ClientManifest Publish(string folder, string version, int protocol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(protocol, 0);

        File.WriteAllText(Path.Combine(folder, ClientLocator.VersionFileName), $"{{\"protocolo\": {protocol}}}\n");
        var manifest = Build(folder, version, protocol);
        AtomicFile.WriteAllText(Path.Combine(folder, ClientManifest.FileName), manifest.ToJson());
        return manifest;
    }

    /// <summary>SHA-256 de um arquivo, em hexadecimal minúsculo.</summary>
    public static string Sha256Hex(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static bool IsIgnored(string relative)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        return comparer.Equals(relative, ClientManifest.FileName)
            || comparer.Equals(relative, ClientManifest.LocalFileName)
            || comparer.Equals(relative, ClientManifest.LocalFileName + ".tmp")
            || relative.StartsWith(ClientManifest.StagingFolderName + "/", StringComparison.OrdinalIgnoreCase);
    }
}
