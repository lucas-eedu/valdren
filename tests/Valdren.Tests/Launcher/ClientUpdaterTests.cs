using System.Net;
using System.Text;
using Valdren.Launcher.Core;
using Valdren.Launcher.Core.Update;

namespace Valdren.Tests.Launcher;

public sealed class ClientUpdaterTests : IDisposable
{
    private const string BaseUrl = "https://atualizacao.exemplo/cliente/";

    private readonly TempDirectory _game = new();
    private readonly TempDirectory _release = new();
    private readonly FakeServer _server = new();

    public void Dispose()
    {
        _game.Dispose();
        _release.Dispose();
        _server.Dispose();
    }

    private static void Write(string folder, string relative, string contents)
    {
        var path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
    }

    /// <summary>Gera o manifesto da pasta de publicação e põe tudo no servidor falso.</summary>
    private void Publish(string version = "1.0.0", int protocol = 21)
    {
        ManifestBuilder.Publish(_release.Path, version, protocol);
        _server.Files.Clear();
        foreach (var file in Directory.EnumerateFiles(_release.Path, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(_release.Path, file).Replace(Path.DirectorySeparatorChar, '/');
            _server.Files[relative] = File.ReadAllBytes(file);
        }
    }

    private ClientUpdater Updater(string? url = BaseUrl, long maxFileBytes = 1024 * 1024, int attempts = 3) =>
        new(url, _game.Path, _server, TimeSpan.FromSeconds(10), maxFileBytes, attempts);

    private static Dictionary<string, byte[]> Snapshot(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .ToDictionary(file => Path.GetRelativePath(folder, file), File.ReadAllBytes);

    private static void AssertSameBytes(Dictionary<string, byte[]> expected, Dictionary<string, byte[]> actual)
    {
        Assert.Equal(expected.Keys.Order(), actual.Keys.Order());
        foreach (var (path, bytes) in expected)
        {
            Assert.Equal(bytes, actual[path]);
        }
    }

    /// <summary>Instala a versão 1: Valdren.exe, a.txt e z.txt.</summary>
    private async Task InstallVersionOneAsync()
    {
        Write(_release.Path, "Valdren.exe", "executavel v1");
        Write(_release.Path, "data/a.txt", "aaaa");
        Write(_release.Path, "data/z.txt", "zzzz");
        Publish("1.0.0");
        var result = await Updater().UpdateAsync();
        Assert.Equal(UpdateOutcome.Updated, result.Outcome);
        _server.Requests.Clear();
    }

    /// <summary>Publica a versão 2, que muda a.txt e z.txt (mesmo tamanho).</summary>
    private void PublishVersionTwo()
    {
        Write(_release.Path, "data/a.txt", "AAAA");
        Write(_release.Path, "data/z.txt", "ZZZZ");
        Publish("2.0.0");
    }

    [Fact]
    public async Task FullUpdate_InstallsEverythingAndWritesLocalManifest()
    {
        Write(_release.Path, "Valdren.exe", "executavel");
        Write(_release.Path, "data/Valdren.pck", "pacote do jogo");
        Write(_release.Path, "data/sub pasta/leia-me.txt", "texto");
        Publish("0.2.0", 33);

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.Updated, result.Outcome);
        Assert.Equal(4, result.FilesDownloaded);
        foreach (var (path, bytes) in _server.Files.Where(pair => pair.Key != ClientManifest.FileName))
        {
            Assert.Equal(bytes, File.ReadAllBytes(UpdatePlanner.FullPath(_game.Path, path)));
        }

        Assert.True(File.Exists(Path.Combine(_game.Path, ClientManifest.LocalFileName)));
        Assert.False(Directory.Exists(Path.Combine(_game.Path, ClientManifest.StagingFolderName)));
        Assert.Equal(33, ClientLocator.InstalledProtocolVersion(_game.Path));
        Assert.True(ClientLocator.ClientExists(_game.Path, ClientPlatform.Windows));
    }

    [Fact]
    public async Task MissingGameFolder_IsCreatedAndClientInstalled()
    {
        var gameFolder = Path.Combine(_game.Path, "Valdren", "jogo");
        Write(_release.Path, "Valdren.exe", "executavel");
        Write(_release.Path, "data/Valdren.pck", "pacote do jogo");
        Publish("0.2.0", 33);
        Assert.False(Directory.Exists(gameFolder));

        var updater = new ClientUpdater(BaseUrl, gameFolder, _server, TimeSpan.FromSeconds(10), 1024 * 1024, 3);
        var result = await updater.UpdateAsync();

        Assert.Equal(UpdateOutcome.Updated, result.Outcome);
        Assert.True(Directory.Exists(gameFolder));
        foreach (var (path, bytes) in _server.Files.Where(pair => pair.Key != ClientManifest.FileName))
        {
            Assert.Equal(bytes, File.ReadAllBytes(UpdatePlanner.FullPath(gameFolder, path)));
        }

        Assert.True(File.Exists(Path.Combine(gameFolder, ClientManifest.LocalFileName)));
        Assert.Equal(33, ClientLocator.InstalledProtocolVersion(gameFolder));
        Assert.True(ClientLocator.ClientExists(gameFolder, ClientPlatform.Windows));
    }

    [Fact]
    public async Task SecondRun_DownloadsNothing()
    {
        await InstallVersionOneAsync();

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.UpToDate, result.Outcome);
        Assert.Equal([ClientManifest.FileName], _server.Requests);
    }

    [Fact]
    public async Task OnlyChangedFiles_AreDownloaded()
    {
        await InstallVersionOneAsync();
        Write(_release.Path, "data/z.txt", "ZZZZ");
        Publish("1.0.1");

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.Updated, result.Outcome);
        Assert.Equal([ClientManifest.FileName, "data/z.txt"], _server.Requests);
        Assert.Equal("ZZZZ", File.ReadAllText(Path.Combine(_game.Path, "data", "z.txt")));
    }

    [Fact]
    public async Task RemovedFiles_AreDeleted_PlayerFilesKept()
    {
        await InstallVersionOneAsync();
        Write(_game.Path, "capturas/foto.png", "minha foto");
        File.Delete(Path.Combine(_release.Path, "data", "a.txt"));
        Publish("1.1.0");

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.Updated, result.Outcome);
        Assert.Equal(1, result.FilesDeleted);
        Assert.False(File.Exists(Path.Combine(_game.Path, "data", "a.txt")));
        Assert.Equal("minha foto", File.ReadAllText(Path.Combine(_game.Path, "capturas", "foto.png")));
    }

    [Fact]
    public async Task WrongHash_AbortsAndKeepsGameFolderByteForByte()
    {
        await InstallVersionOneAsync();
        PublishVersionTwo();
        _server.Files["data/z.txt"] = Encoding.UTF8.GetBytes("XXXX");
        var before = Snapshot(_game.Path);

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, result.Outcome);
        Assert.True(result.PreviousClientKept);
        Assert.Contains("SHA-256", result.Reason, StringComparison.Ordinal);
        AssertSameBytes(before, Snapshot(_game.Path));
        Assert.Single(_server.Requests, path => path == "data/z.txt");
    }

    [Fact]
    public async Task NetworkDropMidDownload_KeepsPreviousClient()
    {
        await InstallVersionOneAsync();
        PublishVersionTwo();
        _server.Respond = path => path == "data/z.txt"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream(_server.Files[path], failAfter: 2)) }
            : null;
        var before = Snapshot(_game.Path);

        var result = await Updater(attempts: 3).UpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, result.Outcome);
        AssertSameBytes(before, Snapshot(_game.Path));
        Assert.Equal(3, _server.Requests.Count(path => path == "data/z.txt"));
        Assert.False(Directory.Exists(Path.Combine(_game.Path, ClientManifest.StagingFolderName)));
    }

    [Fact]
    public async Task NetworkDropOnce_IsRetried()
    {
        await InstallVersionOneAsync();
        PublishVersionTwo();
        var failed = false;
        _server.Respond = path =>
        {
            if (path != "data/z.txt" || failed)
            {
                return null;
            }

            failed = true;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream(_server.Files[path], failAfter: 2)) };
        };

        var result = await Updater(attempts: 3).UpdateAsync();

        Assert.Equal(UpdateOutcome.Updated, result.Outcome);
        Assert.Equal("ZZZZ", File.ReadAllText(Path.Combine(_game.Path, "data", "z.txt")));
    }

    [Fact]
    public async Task ServerError_KeepsPreviousClient()
    {
        await InstallVersionOneAsync();
        PublishVersionTwo();
        _server.Respond = path => path == "data/a.txt" ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : null;
        var before = Snapshot(_game.Path);

        var result = await Updater(attempts: 2).UpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, result.Outcome);
        AssertSameBytes(before, Snapshot(_game.Path));
    }

    [Fact]
    public async Task Cancellation_KeepsPreviousClient()
    {
        await InstallVersionOneAsync();
        PublishVersionTwo();
        using var cancel = new CancellationTokenSource();
        _server.Respond = path =>
        {
            if (path == "data/z.txt")
            {
                cancel.Cancel();
            }

            return null;
        };
        var before = Snapshot(_game.Path);

        var result = await Updater().UpdateAsync(cancellationToken: cancel.Token);

        Assert.Equal(UpdateOutcome.Failed, result.Outcome);
        AssertSameBytes(before, Snapshot(_game.Path));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DownloadLargerThanDeclared_IsRefused(bool withContentLength)
    {
        await InstallVersionOneAsync();
        PublishVersionTwo();
        var bigger = Encoding.UTF8.GetBytes("ZZZZ e mais um pouco");
        _server.Respond = path => path != "data/z.txt"
            ? null
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = withContentLength
                    ? new ByteArrayContent(bigger)
                    : new StreamContent(new BrokenStream(bigger, failAfter: -1)),
            };
        var before = Snapshot(_game.Path);

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, result.Outcome);
        Assert.Contains("maior que o declarado", result.Reason, StringComparison.Ordinal);
        AssertSameBytes(before, Snapshot(_game.Path));
        Assert.Single(_server.Requests, path => path == "data/z.txt");
    }

    [Fact]
    public async Task FileOverMaximumSize_IsRefusedBeforeDownload()
    {
        Write(_release.Path, "Valdren.exe", new string('x', 2048));
        Publish();

        var result = await Updater(maxFileBytes: 1024).UpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, result.Outcome);
        Assert.Equal([ClientManifest.FileName], _server.Requests);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_game.Path));
    }

    [Fact]
    public async Task InvalidRemoteManifest_KeepsPreviousClient()
    {
        await InstallVersionOneAsync();
        _server.Files[ClientManifest.FileName] = Encoding.UTF8.GetBytes(
            "{\"formato\": 1, \"versao\": \"9\", \"protocolo\": 1, \"arquivos\": [{\"caminho\": \"../fora.txt\", \"tamanho\": 1, \"sha256\": \"" + new string('0', 64) + "\"}]}");
        var before = Snapshot(_game.Path);

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, result.Outcome);
        AssertSameBytes(before, Snapshot(_game.Path));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(_game.Path)!, "fora.txt")));
    }

    [Theory]
    [InlineData("http://atualizacao.exemplo/cliente/")]
    [InlineData("ftp://atualizacao.exemplo/cliente/")]
    [InlineData("")]
    [InlineData(null)]
    public async Task NonHttpsUrl_DisablesUpdate(string? url)
    {
        var updater = Updater(url);

        var result = await updater.UpdateAsync();

        Assert.False(updater.Enabled);
        Assert.Equal(UpdateOutcome.Disabled, result.Outcome);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task Progress_ReachesTotal()
    {
        Write(_release.Path, "Valdren.exe", "executavel");
        Write(_release.Path, "data/Valdren.pck", new string('p', 300_000));
        Publish();
        var recorder = new Recorder();
        var total = ManifestBuilder.Build(_release.Path, "x", 1).Files
            .Where(file => file.Path != ClientManifest.FileName)
            .Sum(file => file.Size);

        var result = await Updater().UpdateAsync(recorder);

        Assert.Equal(UpdateOutcome.Updated, result.Outcome);
        Assert.Equal(UpdatePhase.Checking, recorder.Items[0].Phase);
        var downloads = recorder.Items.Where(item => item.Phase == UpdatePhase.Downloading).ToList();
        Assert.All(downloads, item => Assert.Equal(total, item.BytesTotal));
        Assert.Equal(total, downloads[^1].BytesDone);
        Assert.Equal(1.0, downloads[^1].Fraction);
        Assert.Equal(UpdatePhase.Applying, recorder.Items[^1].Phase);
        Assert.Contains(downloads, item => item.Text == "Baixando data/Valdren.pck (2 de 3)");
    }

    [Fact]
    public async Task FailureDuringSwap_RollsBackAndKeepsGameFolderByteForByte()
    {
        await InstallVersionOneAsync();

        // A v2 muda data/a.txt e acrescenta novo/arq.txt; na pasta do jogo já
        // existe uma pasta com esse nome, então mover o arquivo para lá falha
        // depois de data/a.txt já ter sido trocado.
        Write(_release.Path, "data/a.txt", "AAAA");
        Write(_release.Path, "novo/arq.txt", "arquivo novo");
        Publish("2.0.0");
        Write(_game.Path, "novo/arq.txt/dentro.txt", "do jogador");
        var localManifest = File.ReadAllBytes(Path.Combine(_game.Path, ClientManifest.LocalFileName));
        var before = Snapshot(_game.Path);

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.Failed, result.Outcome);
        Assert.True(result.PreviousClientKept);
        AssertSameBytes(before, Snapshot(_game.Path));
        Assert.Equal("aaaa", File.ReadAllText(Path.Combine(_game.Path, "data", "a.txt")));
        Assert.Equal(localManifest, File.ReadAllBytes(Path.Combine(_game.Path, ClientManifest.LocalFileName)));
        Assert.False(Directory.Exists(Path.Combine(_game.Path, ClientManifest.StagingFolderName)));
    }

    [Fact]
    public async Task InterruptedPreviousSwap_IsRecovered()
    {
        await InstallVersionOneAsync();

        // Simula uma troca interrompida: z.txt foi para a cópia e não voltou.
        var backup = Path.Combine(_game.Path, ClientManifest.StagingFolderName, "copia", "data");
        Directory.CreateDirectory(backup);
        File.Move(Path.Combine(_game.Path, "data", "z.txt"), Path.Combine(backup, "z.txt"));

        var result = await Updater().UpdateAsync();

        Assert.Equal(UpdateOutcome.UpToDate, result.Outcome);
        Assert.Equal("zzzz", File.ReadAllText(Path.Combine(_game.Path, "data", "z.txt")));
        Assert.False(Directory.Exists(Path.Combine(_game.Path, ClientManifest.StagingFolderName)));
    }

    /// <summary>Servidor HTTP falso: devolve os arquivos publicados e anota os pedidos.</summary>
    private sealed class FakeServer : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = new(StringComparer.Ordinal);

        public List<string> Requests { get; } = [];

        public Func<string, HttpResponseMessage?>? Respond { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.Equal(Uri.UriSchemeHttps, request.RequestUri!.Scheme);

            var prefix = new Uri(BaseUrl).AbsolutePath;
            var path = Uri.UnescapeDataString(request.RequestUri.AbsolutePath[prefix.Length..]);
            lock (Requests)
            {
                Requests.Add(path);
            }

            var custom = Respond?.Invoke(path);
            if (custom is not null)
            {
                return Task.FromResult(custom);
            }

            return Task.FromResult(Files.TryGetValue(path, out var bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    /// <summary>Fluxo sem tamanho conhecido que pode cair depois de alguns bytes.</summary>
    private sealed class BrokenStream(byte[] data, int failAfter) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (failAfter >= 0 && _position >= failAfter)
            {
                throw new IOException("conexão caiu");
            }

            var limit = failAfter >= 0 ? failAfter : data.Length;
            var read = Math.Min(count, limit - _position);
            read = Math.Min(read, data.Length - _position);
            if (read <= 0)
            {
                return 0;
            }

            Array.Copy(data, _position, buffer, offset, read);
            _position += read;
            return read;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>Guarda o progresso na hora, sem passar por contexto de sincronização.</summary>
    private sealed class Recorder : IProgress<UpdateProgress>
    {
        public List<UpdateProgress> Items { get; } = [];

        public void Report(UpdateProgress value)
        {
            lock (Items)
            {
                Items.Add(value);
            }
        }
    }
}
