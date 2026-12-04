using Godot;
using Valdren.Shared.Interface;

namespace Valdren.Client;

/// <summary>
/// Alt+Enter alterna entre tela cheia e janela, em qualquer tela (login,
/// seleção, criação e jogo). Decidido em 2026-12-03 (#220); a regra do atalho
/// fica em <see cref="DisplayModeShortcut"/>. Sai da tela cheia para
/// <c>Windowed</c> (PROVISÓRIO), no tamanho de janela do <c>project.godot</c>.
/// O <see cref="Main"/> o adiciona como último filho, para receber a tecla
/// antes do chat e dos campos de texto. Ver
/// <c>docs/tecnico/2026-12-03-resolucao-e-tela-cheia.md</c>.
/// </summary>
public partial class DisplayModeToggle : Node
{
    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key)
        {
            return;
        }

        var isEnter = key.Keycode is Key.Enter or Key.KpEnter
            || key.PhysicalKeycode is Key.Enter or Key.KpEnter;
        if (!DisplayModeShortcut.IsToggle(key.Pressed, key.IsEcho(), key.AltPressed, isEnter))
        {
            return;
        }

        var mode = DisplayServer.WindowGetMode();
        var isFullscreen = mode is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        DisplayServer.WindowSetMode(DisplayModeShortcut.NextIsFullscreen(isFullscreen)
            ? DisplayServer.WindowMode.Fullscreen
            : DisplayServer.WindowMode.Windowed);

        GetViewport().SetInputAsHandled();
    }
}
