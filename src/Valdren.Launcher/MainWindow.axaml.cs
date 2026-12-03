using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Valdren.Launcher.Core;
using Valdren.Shared;

namespace Valdren.Launcher;

/// <summary>
/// Janela principal: notícias, status do servidor, links, Opções e Jogar. A
/// consulta de status e as notícias rodam fora da thread da interface.
/// </summary>
public sealed partial class MainWindow : Window
{
    private const string CheckingText = "Consultando o servidor…";

    private static readonly HttpMessageHandler Http = new SocketsHttpHandler();

    private readonly LauncherConfig _config;
    private readonly string _dataDirectory;
    private LauncherSettings _settings;
    private ServerStatus? _status;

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

    /// <summary>Pasta do jogo em uso: a escolhida em Opções ou a do próprio launcher.</summary>
    private string GameFolder => _settings.GameFolder ?? AppContext.BaseDirectory;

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
    }

    private void UpdatePlayButton()
    {
        if (_status is null)
        {
            PlayButton.IsEnabled = false;
            PlayMessageText.Text = CheckingText;
            return;
        }

        var state = PlayGate.Evaluate(
            _status,
            ClientLocator.InstalledProtocolVersion(GameFolder),
            ClientLocator.ClientExists(GameFolder, ClientLocator.CurrentPlatform));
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
        var options = new OptionsWindow(_settings, LauncherSettings.PathIn(_dataDirectory), GameFolder);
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
