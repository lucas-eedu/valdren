using Godot;

namespace Valdren.Client;

/// <summary>
/// Número de dano sobre quem levou o golpe: sobe, some e se libera. Branco nos
/// outros e vermelho no próprio jogador. Criado na camada dos bonecos, em
/// posições inteiras (o snap de pixel do projeto cuida do resto). Valores
/// provisórios em <c>docs/design/2026-12-02-valores-provisorios-interface-de-combate.md</c>.
/// </summary>
public partial class FloatingNumber : Label
{
    /// <summary>Quanto o número sobe, em pixels. PROVISÓRIO.</summary>
    public const float RiseDistance = 24f;

    /// <summary>Duração da subida até sumir, em segundos. PROVISÓRIO.</summary>
    public const double LifeSeconds = 0.8;

    /// <summary>Largura do rótulo, em pixels (o texto fica centrado). PROVISÓRIO.</summary>
    public const float LabelWidth = 64f;

    /// <summary>Cor do dano nos outros. PROVISÓRIO: branco.</summary>
    public static readonly Color OtherColor = Colors.White;

    /// <summary>Cor do dano no próprio jogador. PROVISÓRIO: vermelho.</summary>
    public static readonly Color SelfColor = Color.FromHtml("#ff5050");

    /// <summary>Prepara o número antes de entrar na árvore.</summary>
    /// <param name="damage">Dano mostrado.</param>
    /// <param name="center">Centro de quem levou o dano, na camada dos bonecos.</param>
    /// <param name="onSelf">Se quem levou o dano é o próprio jogador.</param>
    /// <param name="topHeight">
    /// Altura do alto do desenho acima do centro, em pixels
    /// (<see cref="EntityAvatar.TopHeight"/>): o número nasce acima da cabeça
    /// do boneco em camadas ou acima do círculo.
    /// </param>
    public void Setup(int damage, Vector2 center, bool onSelf, float topHeight)
    {
        Name = "FloatingNumber";
        Text = damage.ToString();
        HorizontalAlignment = HorizontalAlignment.Center;
        MouseFilter = MouseFilterEnum.Ignore;
        // A camada dos bonecos tem Y-sort: o ZIndex vale antes da ordem por Y,
        // então o número fica sempre por cima de qualquer boneco (ZIndex 0).
        ZIndex = 10;
        Size = new Vector2(LabelWidth, 0);
        AddThemeColorOverride("font_color", onSelf ? SelfColor : OtherColor);
        AddThemeColorOverride("font_outline_color", Colors.Black);
        AddThemeConstantOverride("outline_size", 4);
        Position = new Vector2(
            Mathf.Round(center.X - (LabelWidth / 2f)),
            Mathf.Round(center.Y - topHeight - 24f));
    }

    public override void _Ready()
    {
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(this, "position:y", Position.Y - RiseDistance, LifeSeconds);
        tween.TweenProperty(this, "modulate:a", 0f, LifeSeconds);
        tween.Chain().TweenCallback(Callable.From(QueueFree));
    }
}
