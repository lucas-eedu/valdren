namespace Valdren.Launcher.Core;

/// <summary>De onde vieram as notícias mostradas.</summary>
public enum NewsSource
{
    /// <summary>Baixadas agora da URL da configuração.</summary>
    Online,

    /// <summary>Última cópia salva, porque o download falhou ou não há URL.</summary>
    SavedCopy,

    /// <summary>Notícias embutidas no app, porque não há cópia salva.</summary>
    Default,
}

/// <summary>Notícias carregadas e a origem delas.</summary>
public sealed record NewsResult(IReadOnlyList<NewsItem> Items, NewsSource Source)
{
    /// <summary>Texto da origem: "online", "cópia salva" ou "padrão".</summary>
    public string SourceText => Source switch
    {
        NewsSource.Online => "online",
        NewsSource.SavedCopy => "cópia salva",
        _ => "padrão",
    };
}

/// <summary>
/// Busca as notícias: baixa o JSON da URL configurada e, em sucesso, grava a
/// cópia em <c>noticias-cache.json</c> na pasta de dados. Sem rede, URL vazia
/// ou que não seja <c>https://</c>, erro HTTP ou JSON inválido, lê a última
/// cópia; sem cópia, usa as notícias embutidas (<c>noticias-padrao.json</c>).
/// </summary>
public sealed class NewsCache
{
    /// <summary>Nome do arquivo da cópia salva.</summary>
    public const string CacheFileName = "noticias-cache.json";

    /// <summary>Tamanho máximo aceito do JSON baixado (1 MiB).</summary>
    public const int MaxDownloadBytes = 1024 * 1024;

    private const string DefaultResourceName = "Valdren.Launcher.Core.noticias-padrao.json";

    private readonly string _url;
    private readonly TimeSpan _timeout;
    private readonly HttpMessageHandler _handler;
    private readonly string _dataDirectory;
    private readonly string _defaultJson;

    /// <summary>Cria a busca de notícias.</summary>
    /// <param name="url">URL do JSON; vazia, <c>http://</c> ou malformada não baixa nada.</param>
    /// <param name="timeout">Tempo limite do download.</param>
    /// <param name="handler">Handler HTTP (injetável nos testes); não é descartado aqui.</param>
    /// <param name="dataDirectory">Pasta onde fica a cópia salva.</param>
    /// <param name="defaultJson">JSON padrão; nulo usa o embutido no app.</param>
    public NewsCache(string? url, TimeSpan timeout, HttpMessageHandler handler, string dataDirectory, string? defaultJson = null)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentException.ThrowIfNullOrEmpty(dataDirectory);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        _url = LauncherConfig.IsHttpsUrl(url) ? url!.Trim() : string.Empty;
        _timeout = timeout;
        _handler = handler;
        _dataDirectory = dataDirectory;
        _defaultJson = defaultJson ?? ReadEmbeddedDefault();
    }

    /// <summary>Caminho da cópia salva.</summary>
    public string CachePath => Path.Combine(_dataDirectory, CacheFileName);

    /// <summary>Lê o JSON de notícias padrão embutido no app.</summary>
    public static string ReadEmbeddedDefault()
    {
        using var stream = typeof(NewsCache).Assembly.GetManifestResourceStream(DefaultResourceName)
            ?? throw new InvalidOperationException($"Recurso {DefaultResourceName} não encontrado.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Carrega as notícias pela ordem: online, cópia salva, padrão. Nunca lança por falha de rede ou de arquivo.</summary>
    public async Task<NewsResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (_url.Length > 0)
        {
            var downloaded = await TryDownloadAsync(cancellationToken).ConfigureAwait(false);
            if (downloaded is not null && NewsFeed.TryParse(downloaded, out var onlineItems))
            {
                TrySaveCopy(downloaded);
                return new NewsResult(onlineItems, NewsSource.Online);
            }
        }

        if (TryReadCopy(out var copy) && NewsFeed.TryParse(copy, out var savedItems))
        {
            return new NewsResult(savedItems, NewsSource.SavedCopy);
        }

        NewsFeed.TryParse(_defaultJson, out var defaultItems);
        return new NewsResult(defaultItems, NewsSource.Default);
    }

    private async Task<string?> TryDownloadAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = new HttpClient(_handler, disposeHandler: false)
            {
                Timeout = _timeout,
                MaxResponseContentBufferSize = MaxDownloadBytes,
            };
            using var response = await client.GetAsync(_url, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or InvalidOperationException)
        {
            // Sem rede, tempo esgotado ou resposta grande demais: cai na cópia salva.
            return null;
        }
    }

    private bool TryReadCopy(out string contents)
    {
        contents = string.Empty;
        try
        {
            if (!File.Exists(CachePath))
            {
                return false;
            }

            contents = File.ReadAllText(CachePath);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void TrySaveCopy(string contents)
    {
        try
        {
            Directory.CreateDirectory(_dataDirectory);
            AtomicFile.WriteAllText(CachePath, contents);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Sem cópia salva desta vez; as notícias baixadas valem assim mesmo.
        }
    }
}
