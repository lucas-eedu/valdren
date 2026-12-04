using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Progression;
using Valdren.Shared.Stats;

namespace Valdren.Client;

/// <summary>
/// HUD de combate, preso à janela: as barras do próprio jogador (vida, mana e
/// experiência do nível, com o nível) no canto inferior esquerdo, o quadro do
/// alvo (nome, nível e vida) no alto ao centro e o aviso de subida de nível no
/// centro. Criado em código, sem imagem; nenhum controle pega o mouse, para o
/// clique chegar ao mundo. Valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-combate.md</c>.
/// </summary>
public partial class CombatHud : Control
{
    /// <summary>Cor da barra de vida. PROVISÓRIO.</summary>
    public static readonly Color HpColor = Color.FromHtml("#c03030");

    /// <summary>Cor da barra de mana. PROVISÓRIO.</summary>
    public static readonly Color MpColor = Color.FromHtml("#3050c0");

    /// <summary>Cor da barra de experiência. PROVISÓRIO.</summary>
    public static readonly Color ExperienceColor = Color.FromHtml("#d0b040");

    /// <summary>Cor do fundo das barras. PROVISÓRIO.</summary>
    public static readonly Color BarBackgroundColor = Color.FromHtml("#202020");

    /// <summary>Tempo do aviso de subida de nível na tela, em segundos. PROVISÓRIO.</summary>
    public const double LevelUpSeconds = 3.0;

    /// <summary>Tamanho de cada barra, em pixels. PROVISÓRIO.</summary>
    public static readonly Vector2 BarSize = new(220, 18);

    /// <summary>Distância até a borda da janela, em pixels. PROVISÓRIO.</summary>
    public const int Margin = 8;

    private Label _levelLabel = null!;
    private ProgressBar _hpBar = null!;
    private Label _hpText = null!;
    private ProgressBar _mpBar = null!;
    private Label _mpText = null!;
    private ProgressBar _experienceBar = null!;
    private Label _experienceText = null!;

    private Control _targetFrame = null!;
    private Label _targetName = null!;
    private Label _targetLevel = null!;
    private ProgressBar _targetHpBar = null!;

    private Label _levelUpLabel = null!;
    private ulong _levelUpHideAtMs;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        // O nó já está na árvore com tamanho 0: SetAnchorsPreset manteria esse
        // tamanho (recalcula os offsets). Zerar os offsets faz cobrir a tela (#220).
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Barras do jogador, no canto inferior esquerdo.
        var player = new VBoxContainer { Name = "PlayerBars", MouseFilter = MouseFilterEnum.Ignore };
        player.SetAnchorsPreset(LayoutPreset.BottomLeft);
        player.GrowVertical = GrowDirection.Begin;
        player.OffsetLeft = Margin;
        player.OffsetBottom = -Margin;
        AddChild(player);

        _levelLabel = NewLabel(HorizontalAlignment.Left);
        player.AddChild(_levelLabel);
        (_hpBar, _hpText) = NewBar(HpColor, withText: true);
        player.AddChild(_hpBar);
        (_mpBar, _mpText) = NewBar(MpColor, withText: true);
        player.AddChild(_mpBar);
        (_experienceBar, _experienceText) = NewBar(ExperienceColor, withText: true);
        player.AddChild(_experienceBar);

        // Quadro do alvo, no alto ao centro.
        var target = new VBoxContainer { Name = "TargetFrame", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        target.SetAnchorsPreset(LayoutPreset.CenterTop);
        target.GrowHorizontal = GrowDirection.Both;
        target.OffsetTop = Margin;
        target.OffsetLeft = -BarSize.X / 2f;
        target.OffsetRight = BarSize.X / 2f;
        AddChild(target);
        _targetFrame = target;

        _targetName = NewLabel(HorizontalAlignment.Center);
        target.AddChild(_targetName);
        _targetLevel = NewLabel(HorizontalAlignment.Center);
        target.AddChild(_targetLevel);
        (_targetHpBar, _) = NewBar(HpColor, withText: false);
        target.AddChild(_targetHpBar);

        // Aviso de subida de nível, no centro.
        _levelUpLabel = NewLabel(HorizontalAlignment.Center);
        _levelUpLabel.VerticalAlignment = VerticalAlignment.Center;
        _levelUpLabel.SetAnchorsPreset(LayoutPreset.FullRect);
        _levelUpLabel.Visible = false;
        _levelUpLabel.AddThemeColorOverride("font_color", ExperienceColor);
        AddChild(_levelUpLabel);

        Clear();
    }

    public override void _Process(double delta)
    {
        if (_levelUpLabel.Visible && Time.GetTicksMsec() >= _levelUpHideAtMs)
        {
            _levelUpLabel.Visible = false;
        }
    }

    /// <summary>Atualiza as barras e o nível do próprio jogador.</summary>
    /// <param name="data">Dados do jogo, para a curva de experiência; <c>null</c> deixa a barra vazia.</param>
    public void SetPlayerStatus(int level, long experience, int currentHp, int maxHp, int currentMp, int maxMp, GameData? data)
    {
        _levelLabel.Text = PlayerMessages.PlayerLevel(level);

        _hpBar.Value = HudFractions.Fraction(currentHp, maxHp);
        _hpText.Text = PlayerMessages.HpBar(currentHp, maxHp);

        _mpBar.Value = HudFractions.Fraction(currentMp, maxMp);
        _mpText.Text = PlayerMessages.MpBar(currentMp, maxMp);

        _experienceBar.Value = data is null ? 0 : HudFractions.Experience(data, level, experience);
        _experienceText.Text = level >= StatCalculator.MaxLevel
            ? PlayerMessages.ExperienceMax
            : PlayerMessages.ExperienceBar(experience, data?.ExperienceToNext(level) ?? 0);
    }

    /// <summary>Mostra o quadro do alvo com o nome, o nível e a vida em milésimos.</summary>
    public void ShowTarget(string name, int level, int hpPermille)
    {
        _targetName.Text = name;
        _targetLevel.Text = PlayerMessages.TargetLevel(level);
        _targetHpBar.Value = HudFractions.FromPermille(hpPermille);
        _targetFrame.Visible = true;
    }

    /// <summary>Esconde o quadro do alvo.</summary>
    public void HideTarget()
    {
        _targetFrame.Visible = false;
    }

    /// <summary>Mostra o aviso de subida de nível por alguns segundos.</summary>
    public void ShowLevelUp(int level)
    {
        _levelUpLabel.Text = PlayerMessages.LevelReached(level);
        _levelUpLabel.Visible = true;
        _levelUpHideAtMs = Time.GetTicksMsec() + (ulong)(LevelUpSeconds * 1000);
    }

    /// <summary>Volta ao estado vazio: barras zeradas, sem alvo e sem aviso.</summary>
    public void Clear()
    {
        _levelLabel.Text = string.Empty;
        _hpBar.Value = 0;
        _hpText.Text = string.Empty;
        _mpBar.Value = 0;
        _mpText.Text = string.Empty;
        _experienceBar.Value = 0;
        _experienceText.Text = string.Empty;
        HideTarget();
        _levelUpLabel.Visible = false;
    }

    private static Label NewLabel(HorizontalAlignment alignment) => new()
    {
        HorizontalAlignment = alignment,
        MouseFilter = MouseFilterEnum.Ignore,
    };

    private static (ProgressBar Bar, Label Text) NewBar(Color fill, bool withText)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Step = 0,
            ShowPercentage = false,
            CustomMinimumSize = BarSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = fill });
        bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = BarBackgroundColor });

        var text = NewLabel(HorizontalAlignment.Center);
        text.VerticalAlignment = VerticalAlignment.Center;
        text.SetAnchorsPreset(LayoutPreset.FullRect);
        text.Visible = withText;
        bar.AddChild(text);

        return (bar, text);
    }
}
