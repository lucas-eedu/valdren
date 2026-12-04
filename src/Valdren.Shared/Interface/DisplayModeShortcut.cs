namespace Valdren.Shared.Interface;

/// <summary>
/// Atalho que alterna tela cheia e janela no cliente: Alt+Enter (decidido em
/// 2026-12-03, #220). Funções puras, sem Godot; o cliente traduz a tecla do
/// Godot para estes parâmetros (ver <c>client/DisplayModeToggle.cs</c>).
/// </summary>
public static class DisplayModeShortcut
{
    /// <summary>
    /// Verdadeiro só quando a tecla acabou de ser pressionada (sem eco de
    /// tecla segurada), com Alt segurado e a tecla é Enter (o principal ou o
    /// do teclado numérico).
    /// </summary>
    /// <param name="pressed">A tecla foi pressionada (falso ao soltar).</param>
    /// <param name="echo">O evento é a repetição de uma tecla segurada.</param>
    /// <param name="altPressed">Alt está segurado.</param>
    /// <param name="isEnterKey">A tecla é Enter ou o Enter do teclado numérico.</param>
    public static bool IsToggle(bool pressed, bool echo, bool altPressed, bool isEnterKey) =>
        pressed && !echo && altPressed && isEnterKey;

    /// <summary>O próximo modo depois do atalho: o contrário do atual.</summary>
    /// <param name="isFullscreen">A janela está em tela cheia agora.</param>
    /// <returns>Verdadeiro se o próximo modo é tela cheia.</returns>
    public static bool NextIsFullscreen(bool isFullscreen) => !isFullscreen;
}
