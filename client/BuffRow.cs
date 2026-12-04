using Godot;
using Valdren.Shared.ActionBar;

namespace Valdren.Client;

/// <summary>
/// Fileira dos buffs e debuffs ativos do próprio jogador, acima da mana (ver
/// <c>docs/tecnico/barra-de-acao.md</c>): o ícone da skill que aplicou o
/// efeito (<see cref="SkillIconTextures"/>) e o tempo restante embaixo
/// (<see cref="ActionBarTexts.BuffTime"/>), em ordem de chegada; debuff com
/// borda vermelha. Até <see cref="ActionBarLayout.MaxVisibleBuffs"/> ícones;
/// com mais, os 8 primeiros e "+N". Só desenha: o estado é o
/// <see cref="ActiveEffectsView"/>. Não pega o mouse. Valores PROVISÓRIOS.
/// </summary>
public partial class BuffRow : Control
{
    /// <summary>Borda do debuff. PROVISÓRIO.</summary>
    public static readonly Color DebuffBorderColor = Color.FromHtml("#d03030");

    /// <summary>Borda do buff. PROVISÓRIO.</summary>
    public static readonly Color BuffBorderColor = new(0.5f, 0.5f, 0.5f);

    /// <summary>Tamanho da fonte do tempo, em pixels. PROVISÓRIO.</summary>
    public const int TimeFontSize = 9;

    /// <summary>Efeitos a mostrar; <c>null</c> não desenha nada.</summary>
    public ActiveEffectsView? Effects { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            // O tempo corre sozinho: redesenha a cada quadro.
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (Effects is null)
        {
            return;
        }

        var nowMs = (long)Time.GetTicksMsec();
        var active = Effects.Active(nowMs);
        var max = ActionBarLayout.MaxVisibleBuffs;
        var shown = active.Count > max ? max - 1 : active.Count;
        var font = ThemeDB.FallbackFont;
        var step = ActionBarLayout.BuffIconSize + ActionBarLayout.SlotGap;
        for (var i = 0; i < shown; i++)
        {
            var effect = active[i];
            var rect = new Rect2(i * step, 0, ActionBarLayout.BuffIconSize, ActionBarLayout.BuffIconSize);
            DrawRect(rect, CombatHud.BarBackgroundColor);
            if (SkillIconTextures.Get(effect.SkillId) is { } icon)
            {
                DrawTextureRect(icon, rect, tile: false);
            }

            DrawRect(rect, effect.IsDebuff ? DebuffBorderColor : BuffBorderColor, filled: false);
            DrawString(
                font,
                new Vector2(rect.Position.X, ActionBarLayout.BuffRowHeight - 1),
                ActionBarTexts.BuffTime(effect.RemainingMs(nowMs)),
                HorizontalAlignment.Center,
                ActionBarLayout.BuffIconSize,
                TimeFontSize);
        }

        if (active.Count > shown)
        {
            DrawString(
                font,
                new Vector2(shown * step, ActionBarLayout.BuffIconSize - 4),
                ActionBarTexts.MoreBuffs(active.Count - shown),
                HorizontalAlignment.Center,
                ActionBarLayout.BuffIconSize,
                TimeFontSize + 2);
        }
    }
}
