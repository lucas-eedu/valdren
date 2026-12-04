using System.Globalization;
using Godot;
using SharedSkillBar = Valdren.Shared.Skills.SkillBar;

namespace Valdren.Client;

/// <summary>
/// Barra de skills do HUD, presa à janela no centro inferior: 5 espaços
/// (teclas 1 a 5) com o ícone da skill, o número da tecla no canto, a recarga
/// escurecida com os segundos restantes e o tom vermelho quando falta mana.
/// Só desenha: o estado (skills, recargas) é o <see cref="SharedSkillBar"/>
/// da biblioteca compartilhada, e a mana vem do último <c>PlayerStatus</c>.
/// Nenhum espaço pega o mouse, para o clique chegar ao mundo. Valores
/// provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>.
/// </summary>
public partial class SkillBar : Control
{
    /// <summary>Lado de cada espaço, em pixels. PROVISÓRIO.</summary>
    public const int SlotPixels = 40;

    /// <summary>Espaço entre os espaços, em pixels. PROVISÓRIO.</summary>
    public const int GapPixels = 4;

    /// <summary>Camada da recarga: preto a 60 %. PROVISÓRIO.</summary>
    public static readonly Color CooldownColor = new(0f, 0f, 0f, 0.6f);

    /// <summary>Tom da falta de mana: a cor da vida do HUD a 50 %. PROVISÓRIO.</summary>
    public static readonly Color NoManaColor = new(CombatHud.HpColor, 0.5f);

    /// <summary>Fundo do espaço. PROVISÓRIO: o das barras do HUD.</summary>
    public static readonly Color SlotBackgroundColor = CombatHud.BarBackgroundColor;

    /// <summary>Borda do espaço. PROVISÓRIO.</summary>
    public static readonly Color SlotBorderColor = new(0.5f, 0.5f, 0.5f);

    /// <summary>Tamanho da fonte do número da tecla, em pixels. PROVISÓRIO.</summary>
    public const int KeyFontSize = 11;

    /// <summary>Tamanho da fonte dos segundos da recarga, em pixels. PROVISÓRIO.</summary>
    public const int CooldownFontSize = 16;

    /// <summary>Estado da barra; <c>null</c> mostra os espaços vazios.</summary>
    public SharedSkillBar? Model { get; set; }

    /// <summary>Mana atual do próprio jogador (do último <c>PlayerStatus</c>).</summary>
    public int CurrentMp { get; set; }

    /// <summary>Largura total da barra, em pixels.</summary>
    public static int WidthPixels => (SharedSkillBar.SlotCount * SlotPixels) + ((SharedSkillBar.SlotCount - 1) * GapPixels);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(WidthPixels, SlotPixels);
        SetAnchorsPreset(LayoutPreset.CenterBottom);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = -WidthPixels / 2f;
        OffsetRight = WidthPixels / 2f;
        OffsetTop = -CombatHud.Margin - SlotPixels;
        OffsetBottom = -CombatHud.Margin;
    }

    public override void _Process(double delta)
    {
        if (Visible)
        {
            // A recarga corre sozinha: redesenha a cada quadro.
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        var nowMs = (long)Time.GetTicksMsec();
        for (var i = 0; i < SharedSkillBar.SlotCount; i++)
        {
            var rect = new Rect2(i * (SlotPixels + GapPixels), 0, SlotPixels, SlotPixels);
            DrawRect(rect, SlotBackgroundColor);

            if (Model?.SkillAt(i) is { } skill)
            {
                if (SkillIconTextures.Get(skill.Id) is { } icon)
                {
                    DrawTextureRect(icon, rect, tile: false);
                }

                if (SharedSkillBar.LacksMana(skill, CurrentMp))
                {
                    DrawRect(rect, NoManaColor);
                }

                var seconds = Model.RemainingCooldownSeconds(skill.Id, nowMs);
                if (seconds > 0)
                {
                    DrawRect(rect, CooldownColor);
                    DrawString(
                        font,
                        new Vector2(rect.Position.X, rect.Position.Y + (SlotPixels / 2f) + (CooldownFontSize / 3f)),
                        seconds.ToString(CultureInfo.InvariantCulture),
                        HorizontalAlignment.Center,
                        SlotPixels,
                        CooldownFontSize);
                }
            }

            DrawRect(rect, SlotBorderColor, filled: false);
            DrawString(
                font,
                new Vector2(rect.Position.X + 3, rect.Position.Y + KeyFontSize),
                (i + 1).ToString(CultureInfo.InvariantCulture),
                HorizontalAlignment.Left,
                -1,
                KeyFontSize);
        }
    }
}
