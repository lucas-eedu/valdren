using System;
using Godot;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Progression;

namespace Valdren.Client;

/// <summary>
/// Barra de ação do HUD (ver <c>docs/tecnico/barra-de-acao.md</c>), presa ao
/// centro inferior nas posições do <see cref="ActionBarLayout"/>: o fundo do
/// kit de interface (<c>panel_brown.png</c> em 9-slice), os 24 espaços
/// (<see cref="ActionBarSlotControl"/>), o espaço central com o nível (sem
/// ação nem tecla), a vida acima do bloco esquerdo e a mana acima do direito
/// ("atual / máximo") e a fileira de buffs (<see cref="BuffRow"/>). Só
/// desenha e repassa os gestos pelos eventos: o estado é o
/// <see cref="ClientActionBar"/>, o inventário é o <see cref="ClientItemState"/>
/// e a tela só muda com as respostas do servidor. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-barra-de-acao.md</c>.
/// </summary>
public partial class ActionBarHud : Control
{
    /// <summary>Largura da viewport base do projeto.</summary>
    public const int BaseWidth = 960;

    /// <summary>Altura da viewport base do projeto.</summary>
    public const int BaseHeight = 540;

    /// <summary>Margem do 9-slice do fundo, em pixels. PROVISÓRIO.</summary>
    public const int BackgroundPatchMargin = 16;

    /// <summary>Folga do fundo em volta dos espaços, em pixels. PROVISÓRIO.</summary>
    public const int BackgroundPadding = 4;

    /// <summary>Tamanho da fonte das barras de vida e mana, em pixels. PROVISÓRIO.</summary>
    public const int ResourceFontSize = 11;

    /// <summary>Caminho do fundo da barra (kit CC0 já registrado em <c>docs/arte/licencas.md</c>).</summary>
    public const string BackgroundPath = "res://assets/interface/kenney-rpg/panel_brown.png";

    private readonly ActionBarSlotControl[] _slots = new ActionBarSlotControl[ActionBar.SlotCount];
    private NinePatchRect _background = null!;
    private Panel _center = null!;
    private Label _levelLabel = null!;
    private ProgressBar _hpBar = null!;
    private Label _hpText = null!;
    private ProgressBar _mpBar = null!;
    private Label _mpText = null!;
    private BuffRow _buffRow = null!;
    private Vector2 _laidOutFor = Vector2.Zero;

    /// <summary>Estado da barra; <c>null</c> mostra os espaços vazios.</summary>
    public ClientActionBar? Model { get; set; }

    /// <summary>Inventário espelhado, para o contador dos consumíveis.</summary>
    public ClientItemState? Items { get; set; }

    /// <summary>Dados do jogo, para os nomes e os ícones.</summary>
    public GameData? Data { get; set; }

    /// <summary>Teclas da barra.</summary>
    public ActionBarKeymap Keymap { get; set; } = new();

    /// <summary>Mana atual do próprio jogador (do último <see cref="PlayerStatus"/>).</summary>
    public int CurrentMp { get; private set; }

    /// <summary>Efeitos da própria entidade, para a fileira de buffs.</summary>
    public ActiveEffectsView? Effects
    {
        get => _buffRow?.Effects;
        set
        {
            if (_buffRow is not null)
            {
                _buffRow.Effects = value;
            }
        }
    }

    /// <summary>Clique esquerdo num espaço (o mesmo que a tecla).</summary>
    public event Action<int>? SlotPressed;

    /// <summary>Clique direito num espaço ocupado: inverter o uso automático.</summary>
    public event Action<int>? AutoUseToggled;

    /// <summary>Algo solto num espaço: destino, origem, índice da origem (espaço) e id (skill ou item).</summary>
    public event Action<int, ActionBarDropSource, int, string>? SlotDropped;

    /// <summary>Conteúdo de um espaço arrastado para fora da barra.</summary>
    public event Action<int>? SlotDraggedOut;

    public override void _Ready()
    {
        // Cobre a tela sem pegar o mouse; só os espaços pegam (#220: zerar os offsets).
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _background = new NinePatchRect
        {
            Name = "Background",
            MouseFilter = MouseFilterEnum.Ignore,
            Texture = ResourceLoader.Exists(BackgroundPath) ? GD.Load<Texture2D>(BackgroundPath) : null,
            PatchMarginLeft = BackgroundPatchMargin,
            PatchMarginTop = BackgroundPatchMargin,
            PatchMarginRight = BackgroundPatchMargin,
            PatchMarginBottom = BackgroundPatchMargin,
        };
        AddChild(_background);

        for (var i = 0; i < _slots.Length; i++)
        {
            var slot = new ActionBarSlotControl { Name = $"Slot{i}", SlotIndex = i, Hud = this };
            slot.Pressed += index => SlotPressed?.Invoke(index);
            slot.AutoUseToggled += index => AutoUseToggled?.Invoke(index);
            slot.Dropped += (to, source, index, id) => SlotDropped?.Invoke(to, source, index, id);
            slot.DraggedOut += index => SlotDraggedOut?.Invoke(index);
            AddChild(slot);
            _slots[i] = slot;
        }

        _center = new Panel { Name = "Center", MouseFilter = MouseFilterEnum.Ignore };
        _center.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = CombatHud.BarBackgroundColor,
            BorderColor = ActionBarSlotControl.AutoUseColor,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
        });
        AddChild(_center);
        _levelLabel = new Label
        {
            Name = "Level",
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _levelLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _center.AddChild(_levelLabel);

        (_hpBar, _hpText) = NewBar(CombatHud.HpColor);
        AddChild(_hpBar);
        (_mpBar, _mpText) = NewBar(CombatHud.MpColor);
        AddChild(_mpBar);

        _buffRow = new BuffRow { Name = "BuffRow" };
        AddChild(_buffRow);

        Clear();
        Layout();
    }

    public override void _Process(double delta)
    {
        if (GetViewportRect().Size != _laidOutFor)
        {
            Layout();
        }
    }

    /// <summary>Vida, mana e nível do último <see cref="PlayerStatus"/>.</summary>
    public void SetStatus(PlayerStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        CurrentMp = status.CurrentMp;
        _hpBar.Value = HudFractions.Fraction(status.CurrentHp, status.MaxHp);
        _hpText.Text = PlayerMessages.HpBar(status.CurrentHp, status.MaxHp);
        _mpBar.Value = HudFractions.Fraction(status.CurrentMp, status.MaxMp);
        _mpText.Text = PlayerMessages.MpBar(status.CurrentMp, status.MaxMp);
        _levelLabel.Text = status.Level.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Atualiza as dicas dos espaços (depois de mudar a barra ou os dados).</summary>
    public void RefreshSlots()
    {
        foreach (var slot in _slots)
        {
            slot.RefreshTooltip();
        }
    }

    /// <summary>Volta ao estado vazio: barras zeradas, sem nível e sem buffs.</summary>
    public void Clear()
    {
        CurrentMp = 0;
        _hpBar.Value = 0;
        _hpText.Text = string.Empty;
        _mpBar.Value = 0;
        _mpText.Text = string.Empty;
        _levelLabel.Text = string.Empty;
        RefreshSlots();
    }

    /// <summary>
    /// Nome da tecla física no formato do <see cref="ActionBarKeymap"/>: o nome
    /// do enum do Godot, com <c>Key1</c> a <c>Key0</c> virando <c>1</c> a <c>0</c>
    /// (<c>Minus</c>, <c>Equal</c>, <c>F7</c>, <c>Q</c> ficam como estão).
    /// </summary>
    public static string KeyName(Key key)
    {
        var name = key.ToString();
        return name.Length == 4 && name.StartsWith("Key", StringComparison.Ordinal) && char.IsDigit(name[3])
            ? name[3..]
            : name;
    }

    /// <summary>
    /// Põe um controle preso ao centro inferior da janela, no retângulo do
    /// layout da base 960×540 (a mesma distância do centro e da borda de baixo
    /// em qualquer tamanho de janela).
    /// </summary>
    public static void AnchorToCenterBottom(Control control, LayoutRect rect)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetAnchorsPreset(LayoutPreset.CenterBottom);
        control.OffsetLeft = rect.X - (BaseWidth / 2f);
        control.OffsetRight = rect.Right - (BaseWidth / 2f);
        control.OffsetTop = rect.Y - BaseHeight;
        control.OffsetBottom = rect.Bottom - BaseHeight;
    }

    private void Layout()
    {
        var size = GetViewportRect().Size;
        _laidOutFor = size;
        var layout = ActionBarLayout.For((int)size.X, (int)size.Y);

        Place(_background, Grow(layout.Bar, BackgroundPadding));
        for (var i = 0; i < _slots.Length; i++)
        {
            Place(_slots[i], layout.SlotRect(i));
        }

        Place(_center, layout.Center);
        Place(_hpBar, layout.HpBar);
        Place(_mpBar, layout.MpBar);
        Place(_buffRow, layout.BuffRow);
    }

    private static LayoutRect Grow(LayoutRect rect, int by) =>
        new(rect.X - by, rect.Y - by, rect.Width + (2 * by), rect.Height + (2 * by));

    private static void Place(Control control, LayoutRect rect)
    {
        control.Position = new Vector2(rect.X, rect.Y);
        control.Size = new Vector2(rect.Width, rect.Height);
    }

    private static (ProgressBar Bar, Label Text) NewBar(Color fill)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Step = 0,
            ShowPercentage = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = fill });
        bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = CombatHud.BarBackgroundColor });

        var text = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        text.AddThemeFontSizeOverride("font_size", ResourceFontSize);
        text.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bar.AddChild(text);

        return (bar, text);
    }
}
