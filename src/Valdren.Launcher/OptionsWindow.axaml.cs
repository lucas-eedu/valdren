using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Valdren.Launcher.Core;

namespace Valdren.Launcher;

/// <summary>
/// Opções do launcher: escolher a pasta do jogo (seletor de pasta do
/// Avalonia), ver a pasta atual e salvar em <see cref="LauncherSettings"/>.
/// Fecha com <c>true</c> quando salvou.
/// </summary>
public sealed partial class OptionsWindow : Window
{
    private readonly LauncherSettings _settings;
    private readonly string _settingsPath;
    private string _folder;

    /// <summary>Construtor sem parâmetros, só para o designer do Avalonia.</summary>
    public OptionsWindow()
        : this(new LauncherSettings(), LauncherSettings.PathIn(LauncherSettings.DefaultDataDirectory()), LauncherSettings.DefaultGameFolder() ?? string.Empty)
    {
    }

    /// <summary>Cria a janela com a configuração atual.</summary>
    /// <param name="settings">Configuração do usuário.</param>
    /// <param name="settingsPath">Onde gravar a configuração.</param>
    /// <param name="currentFolder">Pasta do jogo em uso.</param>
    public OptionsWindow(LauncherSettings settings, string settingsPath, string currentFolder)
    {
        ArgumentNullException.ThrowIfNull(settings);
        InitializeComponent();
        _settings = settings;
        _settingsPath = settingsPath;
        _folder = currentFolder;
        FolderText.Text = _folder;
    }

    private async void OnChooseClick(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Pasta do jogo",
            AllowMultiple = false,
        });

        var path = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (!string.IsNullOrEmpty(path))
        {
            _folder = path;
            FolderText.Text = _folder;
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(false);

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        _settings.GameFolder = _folder;
        try
        {
            _settings.Save(_settingsPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FolderText.Text = $"Não foi possível salvar: {ex.Message}";
            return;
        }

        Close(true);
    }
}
