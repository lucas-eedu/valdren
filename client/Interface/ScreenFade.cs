using Godot;

namespace Valdren.Client.Interface;

/// <summary>
/// Fade de entrada das telas: o item começa transparente e chega ao opaco em
/// <see cref="FadeSeconds"/>. Um fade novo no mesmo item mata o anterior
/// (guardado num meta do nó), para dois tweens não disputarem a transparência.
/// </summary>
public static class ScreenFade
{
    /// <summary>Duração do fade de entrada, em segundos. PROVISÓRIO: suave sem atrasar o jogador.</summary>
    public const double FadeSeconds = 0.25;

    // Nome do meta que guarda o tween em curso no próprio item.
    private static readonly StringName TweenMeta = "valdren_screen_fade";

    /// <summary>Põe a transparência do item em 0 e anima até 1 em <paramref name="seconds"/>.</summary>
    public static void FadeIn(CanvasItem item, double seconds = FadeSeconds)
    {
        if (item.HasMeta(TweenMeta) && item.GetMeta(TweenMeta).As<Tween>() is { } previous
            && GodotObject.IsInstanceValid(previous))
        {
            previous.Kill();
        }

        var modulate = item.Modulate;
        modulate.A = 0f;
        item.Modulate = modulate;

        var tween = item.CreateTween();
        tween.TweenProperty(item, "modulate:a", 1f, seconds);
        item.SetMeta(TweenMeta, tween);
    }
}
