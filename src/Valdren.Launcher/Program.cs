using Avalonia;
using Velopack;

namespace Valdren.Launcher;

/// <summary>Entrada do launcher.</summary>
internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // O Velopack precisa rodar antes de tudo: trata os ganchos de
        // instalação, atualização e desinstalação e pode encerrar o processo.
        VelopackApp.Build().Run();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Monta o app (também usado pelo designer do Avalonia).</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
