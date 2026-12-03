using System.Text.Json;
using System.Text.Json.Serialization;

namespace Valdren.Launcher.Core;

/// <summary>Um link opcional do launcher (site, Discord...).</summary>
public sealed class LauncherLink
{
    /// <summary>Texto mostrado.</summary>
    [JsonPropertyName("titulo")]
    public string Title { get; set; } = string.Empty;

    /// <summary>Endereço; só <c>https://</c> é aberto.</summary>
    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;
}

/// <summary>
/// Configuração que vai junto com o app (<c>launcher-config.json</c>, ao lado
/// do executável): de onde vêm as notícias, qual servidor consultar, os tempos
/// limite e os links.
/// </summary>
public sealed class LauncherConfig
{
    /// <summary>Nome do arquivo de configuração do app.</summary>
    public const string FileName = "launcher-config.json";

    /// <summary>Host padrão do servidor.</summary>
    public const string DefaultHost = "127.0.0.1";

    /// <summary>Porta padrão do servidor (igual à <c>ServerOptions.DefaultPort</c>).</summary>
    public const int DefaultPort = 7700;

    /// <summary>Tempo limite padrão da consulta de status, em milissegundos.</summary>
    public const int DefaultStatusTimeoutMs = 3000;

    /// <summary>Tempo limite padrão do download das notícias, em milissegundos.</summary>
    public const int DefaultNewsTimeoutMs = 5000;

    /// <summary>Tempo limite padrão sem resposta de cada download do cliente, em milissegundos.</summary>
    public const int DefaultDownloadTimeoutMs = 30000;

    /// <summary>Tamanho máximo padrão de cada arquivo do cliente, em MB.</summary>
    public const int DefaultMaxFileSizeMb = 512;

    /// <summary>Tentativas padrão por arquivo do cliente.</summary>
    public const int DefaultDownloadAttempts = 3;

    /// <summary>Marca de valores provisórios no arquivo.</summary>
    [JsonPropertyName("provisorio")]
    public bool Provisional { get; set; }

    /// <summary>URL "raw" do JSON de notícias; vazia usa a cópia salva ou a padrão.</summary>
    [JsonPropertyName("noticiasUrl")]
    public string NewsUrl { get; set; } = string.Empty;

    /// <summary>Host do servidor do jogo.</summary>
    [JsonPropertyName("servidorHost")]
    public string Host { get; set; } = DefaultHost;

    /// <summary>Porta do servidor do jogo.</summary>
    [JsonPropertyName("servidorPorta")]
    public int Port { get; set; } = DefaultPort;

    /// <summary>Tempo limite da consulta de status, em milissegundos.</summary>
    [JsonPropertyName("tempoLimiteStatusMs")]
    public int StatusTimeoutMs { get; set; } = DefaultStatusTimeoutMs;

    /// <summary>Tempo limite do download das notícias, em milissegundos.</summary>
    [JsonPropertyName("tempoLimiteNoticiasMs")]
    public int NewsTimeoutMs { get; set; } = DefaultNewsTimeoutMs;

    /// <summary>
    /// Base <c>https://</c> do manifesto e dos arquivos do cliente; vazia ou
    /// que não seja <c>https://</c> desliga a atualização do cliente.
    /// </summary>
    [JsonPropertyName("atualizacaoUrl")]
    public string ClientUpdateUrl { get; set; } = string.Empty;

    /// <summary>
    /// Feed do Velopack para a atualização do próprio launcher (repositório do
    /// GitHub ou URL simples); vazia ou que não seja <c>https://</c> desliga.
    /// </summary>
    [JsonPropertyName("launcherAtualizacaoUrl")]
    public string LauncherUpdateUrl { get; set; } = string.Empty;

    /// <summary>Tempo limite sem resposta de cada download do cliente, em milissegundos.</summary>
    [JsonPropertyName("tempoLimiteDownloadMs")]
    public int DownloadTimeoutMs { get; set; } = DefaultDownloadTimeoutMs;

    /// <summary>Tamanho máximo de cada arquivo do cliente, em MB.</summary>
    [JsonPropertyName("tamanhoMaximoArquivoMb")]
    public int MaxFileSizeMb { get; set; } = DefaultMaxFileSizeMb;

    /// <summary>Tentativas por arquivo do cliente.</summary>
    [JsonPropertyName("tentativasDownload")]
    public int DownloadAttempts { get; set; } = DefaultDownloadAttempts;

    /// <summary>Links opcionais; lista vazia esconde a área de links.</summary>
    [JsonPropertyName("links")]
    public List<LauncherLink> Links { get; set; } = [];

    /// <summary>A atualização do cliente está ligada.</summary>
    [JsonIgnore]
    public bool ClientUpdateEnabled => IsHttpsUrl(ClientUpdateUrl);

    /// <summary>A atualização do launcher está ligada.</summary>
    [JsonIgnore]
    public bool LauncherUpdateEnabled => IsHttpsUrl(LauncherUpdateUrl);

    /// <summary>Tempo limite de cada download do cliente (valor inválido volta ao padrão no <see cref="Load"/>).</summary>
    [JsonIgnore]
    public TimeSpan DownloadTimeout => TimeSpan.FromMilliseconds(DownloadTimeoutMs);

    /// <summary>Tamanho máximo de cada arquivo do cliente, em bytes.</summary>
    [JsonIgnore]
    public long MaxFileBytes => MaxFileSizeMb * 1024L * 1024L;

    /// <summary>Tempo limite da consulta de status (valor inválido usa o padrão).</summary>
    [JsonIgnore]
    public TimeSpan StatusTimeout =>
        TimeSpan.FromMilliseconds(StatusTimeoutMs > 0 ? StatusTimeoutMs : DefaultStatusTimeoutMs);

    /// <summary>Tempo limite do download das notícias (valor inválido usa o padrão).</summary>
    [JsonIgnore]
    public TimeSpan NewsTimeout =>
        TimeSpan.FromMilliseconds(NewsTimeoutMs > 0 ? NewsTimeoutMs : DefaultNewsTimeoutMs);

    /// <summary>Links com título e endereço <c>https://</c>; os outros são ignorados.</summary>
    [JsonIgnore]
    public IReadOnlyList<LauncherLink> ValidLinks =>
        Links.Where(link => !string.IsNullOrWhiteSpace(link.Title) && IsHttpsUrl(link.Url)).ToList();

    /// <summary>
    /// Lê a configuração do app. Arquivo ausente ou inválido devolve a
    /// configuração padrão; host vazio, porta fora de 1 a 65535 e tempo limite,
    /// tamanho máximo ou tentativas de download menores que 1 voltam ao padrão.
    /// </summary>
    public static LauncherConfig Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        LauncherConfig? config = null;
        try
        {
            if (File.Exists(filePath))
            {
                config = JsonSerializer.Deserialize<LauncherConfig>(File.ReadAllText(filePath));
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            config = null;
        }

        config ??= new LauncherConfig();
        config.NewsUrl ??= string.Empty;
        config.Links ??= [];
        if (string.IsNullOrWhiteSpace(config.Host))
        {
            config.Host = DefaultHost;
        }

        if (config.Port is < 1 or > 65535)
        {
            config.Port = DefaultPort;
        }

        config.ClientUpdateUrl = (config.ClientUpdateUrl ?? string.Empty).Trim();
        config.LauncherUpdateUrl = (config.LauncherUpdateUrl ?? string.Empty).Trim();
        if (config.DownloadTimeoutMs <= 0)
        {
            config.DownloadTimeoutMs = DefaultDownloadTimeoutMs;
        }

        if (config.MaxFileSizeMb <= 0)
        {
            config.MaxFileSizeMb = DefaultMaxFileSizeMb;
        }

        if (config.DownloadAttempts <= 0)
        {
            config.DownloadAttempts = DefaultDownloadAttempts;
        }

        return config;
    }

    /// <summary>Diz se o texto é uma URL absoluta <c>https://</c> com host.</summary>
    public static bool IsHttpsUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url)
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && !string.IsNullOrEmpty(uri.Host);
}
