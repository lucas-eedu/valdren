using System.Security.Cryptography;

namespace Valdren.Launcher.Core.Update;

/// <summary>
/// Atualiza o cliente Godot pelo manifesto. Baixa o <c>manifesto.json</c> e os
/// arquivos que mudaram (só <c>https://</c>) para a pasta de preparo
/// <c>&lt;pastaDoJogo&gt;/.valdren-update/</c>, confere tamanho e SHA-256 de
/// cada um e só então troca os arquivos, guardando cópia dos substituídos e
/// apagados. Qualquer erro ou cancelamento restaura o que foi trocado e apaga o
/// preparo: o cliente que já funcionava continua igual.
/// </summary>
public sealed class ClientUpdater
{
    /// <summary>Tamanho máximo aceito do manifesto (8 MiB).</summary>
    public const long MaxManifestBytes = 8L * 1024 * 1024;

    private const string StagedFilesFolder = "arquivos";
    private const string BackupFolder = "copia";
    private const int BufferSize = 81920;

    private readonly Uri? _baseUri;
    private readonly string _gameFolder;
    private readonly HttpMessageHandler _handler;
    private readonly TimeSpan _timeout;
    private readonly long _maxFileBytes;
    private readonly int _attempts;

    /// <summary>Cria o atualizador.</summary>
    /// <param name="baseUrl">Base <c>https://</c> do manifesto e dos arquivos; vazia ou de outro esquema desliga a atualização.</param>
    /// <param name="gameFolder">Pasta do jogo.</param>
    /// <param name="handler">Handler HTTP (injetável nos testes); não é descartado aqui.</param>
    /// <param name="timeout">Tempo limite sem resposta de cada download.</param>
    /// <param name="maxFileBytes">Tamanho máximo de cada arquivo.</param>
    /// <param name="attempts">Tentativas por arquivo.</param>
    public ClientUpdater(string? baseUrl, string gameFolder, HttpMessageHandler handler, TimeSpan timeout, long maxFileBytes, int attempts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameFolder);
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxFileBytes, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(attempts, 0);

        if (LauncherConfig.IsHttpsUrl(baseUrl))
        {
            var text = baseUrl!.Trim();
            _baseUri = new Uri(text.EndsWith('/') ? text : text + "/");
        }

        _gameFolder = gameFolder;
        _handler = handler;
        _timeout = timeout;
        _maxFileBytes = maxFileBytes;
        _attempts = attempts;
    }

    /// <summary>A atualização está ligada (a base é uma URL <c>https://</c>).</summary>
    public bool Enabled => _baseUri is not null;

    private string StagingFolder => Path.Combine(_gameFolder, ClientManifest.StagingFolderName);

    private string LocalManifestPath => Path.Combine(_gameFolder, ClientManifest.LocalFileName);

    /// <summary>Roda a atualização. Nunca lança por falha de rede, de disco ou cancelamento.</summary>
    public async Task<UpdateResult> UpdateAsync(IProgress<UpdateProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        if (_baseUri is null)
        {
            return UpdateResult.Disabled;
        }

        try
        {
            Directory.CreateDirectory(_gameFolder);
            RecoverInterrupted();
            progress?.Report(new UpdateProgress(UpdatePhase.Checking, 0, 0, null, 0, 0));

            using var client = new HttpClient(_handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
            var remote = await DownloadManifestAsync(client, cancellationToken).ConfigureAwait(false);
            var local = ReadLocalManifest();
            var plan = UpdatePlanner.Plan(remote, local, _gameFolder, cancellationToken);
            var remoteJson = remote.ToJson();

            if (plan.IsEmpty)
            {
                if (!LocalManifestMatches(remoteJson))
                {
                    AtomicFile.WriteAllText(LocalManifestPath, remoteJson);
                }

                return UpdateResult.UpToDate;
            }

            var tooLarge = plan.ToDownload.FirstOrDefault(file => file.Size > _maxFileBytes);
            if (tooLarge is not null)
            {
                return UpdateResult.Failed($"{tooLarge.Path} passa do tamanho máximo permitido");
            }

            await DownloadAllAsync(client, plan, progress, cancellationToken).ConfigureAwait(false);

            progress?.Report(new UpdateProgress(UpdatePhase.Applying, plan.DownloadBytes, plan.DownloadBytes, null, plan.ToDownload.Count, plan.ToDownload.Count));
            Apply(plan, remoteJson);
            return UpdateResult.Updated(plan.ToDownload.Count, plan.ToDelete.Count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return UpdateResult.Failed("atualização cancelada");
        }
        catch (Exception ex) when (ex is UpdateException or HttpRequestException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            return UpdateResult.Failed(ex is UpdateException ? ex.Message : $"erro ao atualizar ({ex.Message})");
        }
#pragma warning disable CA1031 // O contrato é nunca lançar: qualquer outro erro vira falha com o cliente anterior mantido.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            // A troca já desfez o que fez (Apply restaura em qualquer exceção);
            // antes dela nada na pasta do jogo foi tocado.
            return UpdateResult.Failed($"erro inesperado ao atualizar ({ex.Message})");
        }
        finally
        {
            TryDeleteStaging();
        }
    }

    private async Task<ClientManifest> DownloadManifestAsync(HttpClient client, CancellationToken cancellationToken)
    {
        var uri = new Uri(_baseUri!, ClientManifest.FileName);
        using var buffer = new MemoryStream();
        await DownloadWithRetryAsync(
            client,
            uri,
            () =>
            {
                buffer.SetLength(0);
                return buffer;
            },
            MaxManifestBytes,
            expectedSize: null,
            onBytes: _ => { },
            cancellationToken).ConfigureAwait(false);

        var json = System.Text.Encoding.UTF8.GetString(buffer.ToArray());
        if (!ClientManifest.TryParse(json, out var manifest, out var error))
        {
            throw new UpdateException($"manifesto recusado: {error}");
        }

        return manifest!;
    }

    private async Task DownloadAllAsync(HttpClient client, UpdatePlan plan, IProgress<UpdateProgress>? progress, CancellationToken cancellationToken)
    {
        var total = plan.DownloadBytes;
        var done = 0L;
        var count = plan.ToDownload.Count;
        var stagedRoot = Path.Combine(StagingFolder, StagedFilesFolder);

        for (var i = 0; i < count; i++)
        {
            var file = plan.ToDownload[i];
            var index = i + 1;
            var before = done;
            progress?.Report(new UpdateProgress(UpdatePhase.Downloading, done, total, file.Path, index, count));

            var target = UpdatePlanner.FullPath(stagedRoot, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var hash = await DownloadWithRetryAsync(
                client,
                FileUri(file.Path),
                () => new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true),
                _maxFileBytes,
                file.Size,
                bytes => progress?.Report(new UpdateProgress(UpdatePhase.Downloading, before + bytes, total, file.Path, index, count)),
                cancellationToken).ConfigureAwait(false);

            if (!string.Equals(hash, file.Sha256, StringComparison.Ordinal))
            {
                throw new UpdateException($"SHA-256 de {file.Path} não confere");
            }

            done = before + file.Size;
        }

        progress?.Report(new UpdateProgress(UpdatePhase.Downloading, total, total, null, count, count));
    }

    private Uri FileUri(string manifestPath)
    {
        var escaped = string.Join('/', manifestPath.Split('/').Select(Uri.EscapeDataString));
        var uri = new Uri(_baseUri!, escaped);
        if (uri.Scheme != Uri.UriSchemeHttps || !string.Equals(uri.Host, _baseUri!.Host, StringComparison.OrdinalIgnoreCase))
        {
            throw new UpdateException($"endereço inválido para {manifestPath}");
        }

        return uri;
    }

    /// <summary>
    /// Baixa com tentativas. Falha de rede, tempo esgotado ou resposta curta
    /// tentam de novo; resposta maior que o declarado é recusada na hora.
    /// Devolve o SHA-256 do que foi baixado.
    /// </summary>
    private async Task<string> DownloadWithRetryAsync(
        HttpClient client,
        Uri uri,
        Func<Stream> openDestination,
        long limit,
        long? expectedSize,
        Action<long> onBytes,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var destination = openDestination();
                try
                {
                    return await DownloadOnceAsync(client, uri, destination, limit, expectedSize, onBytes, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    if (destination is FileStream)
                    {
                        await destination.DisposeAsync().ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex) when (attempt < _attempts && IsRetryable(ex, cancellationToken))
            {
                onBytes(0);
            }
        }
    }

    private static bool IsRetryable(Exception ex, CancellationToken cancellationToken) => ex switch
    {
        UpdateException => false,
        OperationCanceledException => !cancellationToken.IsCancellationRequested,
        HttpRequestException or IOException => true,
        _ => false,
    };

    private async Task<string> DownloadOnceAsync(
        HttpClient client,
        Uri uri,
        Stream destination,
        long limit,
        long? expectedSize,
        Action<long> onBytes,
        CancellationToken cancellationToken)
    {
        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new UpdateException("só endereços https:// são aceitos");
        }

        var allowed = expectedSize ?? limit;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is long declared && declared > allowed)
        {
            throw new UpdateException($"download maior que o declarado: {uri.AbsolutePath}");
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var source = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        var buffer = new byte[BufferSize];
        var received = 0L;
        while (true)
        {
            timeout.CancelAfter(_timeout);
            var read = await source.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            received += read;
            if (received > allowed)
            {
                throw new UpdateException($"download maior que o declarado: {uri.AbsolutePath}");
            }

            hash.AppendData(buffer, 0, read);
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            onBytes(received);
        }

        if (expectedSize is long size && received != size)
        {
            throw new IOException($"download incompleto: {uri.AbsolutePath}");
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>
    /// Troca os arquivos: guarda cópia do que vai ser substituído ou apagado,
    /// move os arquivos conferidos para o lugar e grava o manifesto local por
    /// último. Se algo falhar, desfaz na ordem inversa.
    /// </summary>
    private void Apply(UpdatePlan plan, string remoteJson)
    {
        var stagedRoot = Path.Combine(StagingFolder, StagedFilesFolder);
        var backupRoot = Path.Combine(StagingFolder, BackupFolder);
        var journal = new List<AppliedChange>();
        try
        {
            foreach (var file in plan.ToDownload)
            {
                var target = UpdatePlanner.FullPath(_gameFolder, file.Path);
                var staged = UpdatePlanner.FullPath(stagedRoot, file.Path);
                var change = new AppliedChange(target, MoveToBackup(target, backupRoot, file.Path));
                journal.Add(change);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(staged, target);
                change.Placed = true;
            }

            foreach (var path in plan.ToDelete)
            {
                var target = UpdatePlanner.FullPath(_gameFolder, path);
                journal.Add(new AppliedChange(target, MoveToBackup(target, backupRoot, path)));
            }

            AtomicFile.WriteAllText(LocalManifestPath, remoteJson);
        }
        catch
        {
            Rollback(journal);
            throw;
        }

        // Troca concluída: a cópia sai logo, para uma queda daqui em diante não
        // devolver arquivos antigos na próxima execução.
        TryDeleteFolder(backupRoot);
    }

    private static string? MoveToBackup(string target, string backupRoot, string manifestPath)
    {
        if (!File.Exists(target))
        {
            return null;
        }

        var backup = UpdatePlanner.FullPath(backupRoot, manifestPath);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        File.Move(target, backup, overwrite: true);
        return backup;
    }

    private static void Rollback(List<AppliedChange> journal)
    {
        for (var i = journal.Count - 1; i >= 0; i--)
        {
            var change = journal[i];
            try
            {
                if (change.Placed && File.Exists(change.Target))
                {
                    File.Delete(change.Target);
                }

                if (change.Backup is not null && File.Exists(change.Backup))
                {
                    File.Move(change.Backup, change.Target, overwrite: true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Segue desfazendo o resto; a próxima execução recupera pela cópia que sobrou.
            }
        }
    }

    /// <summary>
    /// Se uma atualização anterior foi interrompida no meio da troca (processo
    /// encerrado), devolve os arquivos guardados na cópia; o planejador baixa de
    /// novo o que ainda estiver diferente.
    /// </summary>
    private void RecoverInterrupted()
    {
        var backupRoot = Path.Combine(StagingFolder, BackupFolder);
        if (Directory.Exists(backupRoot))
        {
            foreach (var backup in Directory.EnumerateFiles(backupRoot, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(backupRoot, backup);
                var target = Path.Combine(_gameFolder, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(backup, target, overwrite: true);
            }
        }

        TryDeleteStaging();
    }

    private void TryDeleteStaging() => TryDeleteFolder(StagingFolder);

    private static void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sobra de preparo: é apagada na próxima atualização.
        }
    }

    private ClientManifest? ReadLocalManifest()
    {
        try
        {
            if (File.Exists(LocalManifestPath)
                && ClientManifest.TryParse(File.ReadAllText(LocalManifestPath), out var local, out _))
            {
                return local;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Manifesto local ilegível: nada é apagado.
        }

        return null;
    }

    private bool LocalManifestMatches(string remoteJson)
    {
        try
        {
            return File.Exists(LocalManifestPath) && File.ReadAllText(LocalManifestPath) == remoteJson;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private sealed class AppliedChange(string target, string? backup)
    {
        public string Target { get; } = target;

        public string? Backup { get; } = backup;

        public bool Placed { get; set; }
    }

    /// <summary>Falha que não adianta tentar de novo (hash errado, download grande demais, manifesto recusado).</summary>
    private sealed class UpdateException(string message) : Exception(message);
}
