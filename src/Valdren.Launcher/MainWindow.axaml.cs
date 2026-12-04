using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Valdren.Launcher.Core;
using Valdren.Launcher.Core.Update;
using Valdren.Shared;

namespace Valdren.Launcher;

/// <summary>
/// Janela principal: notícias, status do servidor, links, atualização,
/// Opções e Jogar. A consulta de status, as notícias e a atualização rodam
/// fora da thread da interface.
/// </summary>
public sealed partial class MainWindow : Window
{
    private const string CheckingText = "Consultando o servidor…";

    private static readonly HttpMessageHandler Http = new SocketsHttpHandler();

    private readonly LauncherConfig _config;
    private readonly string _dataDirectory;
    private LauncherSettings _settings;
    private ServerStatus? _status;
    private bool _updating;

    /// <summary>Cria a janela e começa a carregar notícias e status.</summary>
    public MainWindow()
    {
        InitializeComponent();

        _config = LauncherConfig.Load(Path.Combine(AppContext.BaseDirectory, LauncherConfig.FileName));
        _dataDirectory = LauncherSettings.DefaultDataDirectory();
        _settings = LauncherSettings.Load(LauncherSettings.PathIn(_dataDirectory));

        FooterText.Text = $"Launcher {LauncherVersion()} · Protocolo {Protocol.Version}";
        ServerStatusText.Text = CheckingText;
        BuildLinks();
        UpdatePlayButton();

        Opened += async (_, _) => await RefreshAsync();
    }

    /// <summary>
    /// Pasta do jogo em uso: a escolhida em Opções ou a padrão
    /// (<c>&lt;LocalApplicationData&gt;/Valdren/jogo</c>). Nula se o sistema não
    /// tiver a pasta especial.
    /// </summary>
    private string? GameFolder => _settings.ResolveGameFolder();

    private static string LauncherVersion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "?" : $"{version.Major}.{version.Minor}.{version.Build}";
    }

    private async Task RefreshAsync()
    {
        var newsTask = Task.Run(() =>
            new NewsCache(_config.NewsUrl, _config.NewsTimeout, Http, _dataDirectory).LoadAsync());
        var statusTask = Task.Run(() =>
            ServerStatusProbe.ProbeAsync(_config.Host, _config.Port, _config.StatusTimeout));
        var updateTask = UpdateAsync();

        var status = await statusTask;
        _status = status;
        ServerStatusText.Text = status.Online ? "Servidor online" : "Servidor offline";
        ServerVersionText.Text = status.Online
            ? $"Protocolo do servidor: {status.ProtocolVersion}"
            : status.Reason ?? string.Empty;
        UpdatePlayButton();

        var news = await newsTask;
        NewsList.ItemsSource = news.Items.Select(NewsView.From).ToList();
        NewsSourceText.Text = news.SourceText;

        await updateTask;
    }

    /// <summary>
    /// Atualiza o launcher (Velopack) e depois o cliente (manifesto), fora da
    /// thread da interface. Com as URLs vazias não faz nada.
    /// </summary>
    private async Task UpdateAsync()
    {
        var warning = await Task.Run(() => LauncherSelfUpdate.RunAsync(
            _config,
            text => Dispatcher.UIThread.Post(() => ShowUpdateStatus(text, null)),
            CancellationToken.None));
        if (warning is not null)
        {
            ShowUpdateStatus(warning, null);
        }

        // Sem pasta do jogo (pasta especial indisponível), a atualização fica desligada.
        var gameFolder = GameFolder;
        if (!_config.ClientUpdateEnabled || gameFolder is null)
        {
            return;
        }

        var updater = new ClientUpdater(
            _config.ClientUpdateUrl,
            gameFolder,
            Http,
            _config.DownloadTimeout,
            _config.MaxFileBytes,
            _config.DownloadAttempts);
        var progress = new Progress<UpdateProgress>(OnUpdateProgress);

        _updating = true;
        SetProgressVisible(true);
        FileStatusText.Text = UpdateTexts.Checking;
        UpdatePlayButton();

        UpdateResult result;
        try
        {
            result = await Task.Run(() => updater.UpdateAsync(progress));
        }
        finally
        {
            _updating = false;
            SetProgressVisible(false);
        }

        ShowUpdateStatus(
            result.Outcome == UpdateOutcome.Failed ? UpdateTexts.Failed : UpdateTexts.Updated,
            result.Reason);
        UpdatePlayButton();
    }

    private void OnUpdateProgress(UpdateProgress progress)
    {
        // Avisos atrasados que chegam depois do fim são ignorados.
        if (!_updating)
        {
            return;
        }

        FileStatusText.Text = progress.Text;
        var available = ProgressBarArea.Bounds.Width - ProgressFillLeft.Bounds.Width - ProgressFillRight.Bounds.Width;
        ProgressFill.Width = Math.Max(0, available * progress.Fraction);
    }

    private void SetProgressVisible(bool visible)
    {
        ProgressBarArea.IsVisible = visible;
        FileStatusText.IsVisible = visible;
        ProgressFill.Width = 0;
        if (!visible)
        {
            FileStatusText.Text = string.Empty;
        }
    }

    private void ShowUpdateStatus(string text, string? detail)
    {
        UpdateStatusText.Text = text;
        UpdateStatusText.IsVisible = text.Length > 0;
        ToolTip.SetTip(UpdateStatusText, detail);
    }

    private void UpdatePlayButton()
    {
        if (_status is null)
        {
            PlayButton.IsEnabled = false;
            PlayMessageText.Text = _updating ? PlayGate.UpdatingText : CheckingText;
            return;
        }

        var state = PlayGate.Evaluate(
            _status,
            ClientLocator.InstalledProtocolVersion(GameFolder),
            ClientLocator.ClientExists(GameFolder, ClientLocator.CurrentPlatform),
            _updating);
        PlayButton.IsEnabled = state.CanPlay;
        PlayMessageText.Text = state.Message;
    }

    private void BuildLinks()
    {
        var links = _config.ValidLinks;
        LinksPanel.IsVisible = links.Count > 0;
        foreach (var link in links)
        {
            var button = new Button { Content = link.Title, Tag = link.Url };
            button.Classes.Add("valdren");
            button.Click += OnLinkClick;
            LinksList.Children.Add(button);
        }
    }

    private async void OnLinkClick(object? sender, RoutedEventArgs e)
    {
        // Só abre https://, no navegador do sistema.
        if (sender is Button { Tag: string url }
            && LauncherConfig.IsHttpsUrl(url)
            && GetTopLevel(this) is { } topLevel)
        {
            await topLevel.Launcher.LaunchUriAsync(new Uri(url));
        }
    }

    private async void OnOptionsClick(object? sender, RoutedEventArgs e)
    {
        var options = new OptionsWindow(_settings, LauncherSettings.PathIn(_dataDirectory), GameFolder ?? string.Empty);
        var saved = await options.ShowDialog<bool>(this);
        if (saved)
        {
            _settings = LauncherSettings.Load(LauncherSettings.PathIn(_dataDirectory));
            UpdatePlayButton();
        }
    }

    private void OnPlayClick(object? sender, RoutedEventArgs e)
    {
        UpdatePlayButton();
        if (!PlayButton.IsEnabled)
        {
            return;
        }

        if (!ClientLocator.Launch(GameFolder, ClientLocator.CurrentPlatform))
        {
            PlayMessageText.Text = PlayGate.ChooseFolderText;
        }
    }
}
