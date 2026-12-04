using System;
using Godot;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Hunting;

namespace Valdren.Client.Screens;

/// <summary>
/// Painel do macro de caça (tecla <c>`</c>; ver <c>docs/tecnico/macro-de-caca.md</c>):
/// só o raio, os limiares de vida e de mana, o botão Ligar/Desligar e uma
/// linha de estado. As skills e os itens de uso automático são marcados na
/// barra, com o clique direito. Mudar um ajuste avisa
/// <see cref="SettingsChanged"/> (a cena principal grava e passa ao macro); o
/// botão avisa <see cref="ToggleRequested"/>. Criado em código, sem cena;
/// 300×230 no centro. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-macro-de-caca.md</c>.
/// </summary>
public partial class AutoHuntWindow : PanelContainer
{
    /// <summary>Tamanho da janela, em pixels. PROVISÓRIO.</summary>
    public static readonly Vector2 WindowSize = new(300, 230);

    private SpinBox _radius = null!;
    private SpinBox _hpThreshold = null!;
    private SpinBox _mpThreshold = null!;
    private Button _toggleButton = null!;
    private Label _status = null!;

    /// <summary>O jogador pediu para ligar ou desligar o macro.</summary>
    public event Action? ToggleRequested;

    /// <summary>Um ajuste mudou (já dentro das faixas).</summary>
    public event Action<HuntSettings>? SettingsChanged;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = WindowSize;

        var content = new VBoxContainer { Name = "Content" };
        AddChild(content);

        var header = new HBoxContainer { Name = "Header" };
        content.AddChild(header);
        header.AddChild(new Label { Text = HuntTexts.PanelTitle, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var close = new Button { Text = ActionBarTexts.Close };
        close.Pressed += Close;
        header.AddChild(close);

        var grid = new GridContainer { Name = "Settings", Columns = 2 };
        content.AddChild(grid);
        _radius = AddSpin(grid, HuntTexts.RadiusLabel, HuntSettings.MinRadiusTiles, HuntSettings.MaxRadiusTiles, 1, string.Empty);
        _hpThreshold = AddSpin(grid, HuntTexts.HpThresholdLabel, 0, HuntSettings.MaxThresholdPercent, HuntSettings.ThresholdStep, "%");
        _mpThreshold = AddSpin(grid, HuntTexts.MpThresholdLabel, 0, HuntSettings.MaxThresholdPercent, HuntSettings.ThresholdStep, "%");

        content.AddChild(new Label
        {
            Text = HuntTexts.PanelHint,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(WindowSize.X - 16, 0),
        });

        _toggleButton = new Button { Text = HuntTexts.StartButton };
        _toggleButton.Pressed += () => ToggleRequested?.Invoke();
        content.AddChild(_toggleButton);

        _status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        content.AddChild(_status);

        SetAnchorsPreset(LayoutPreset.Center);
        OffsetLeft = -WindowSize.X / 2f;
        OffsetRight = WindowSize.X / 2f;
        OffsetTop = -WindowSize.Y / 2f;
        OffsetBottom = WindowSize.Y / 2f;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Both;
        Visible = false;
    }

    /// <summary>Mostra os ajustes e o estado (aberto ou não), sem avisar <see cref="SettingsChanged"/>.</summary>
    /// <param name="settings">Ajustes a mostrar.</param>
    /// <param name="active">Se o macro está ligado.</param>
    /// <param name="activeRadius">Raio em uso, com o macro ligado.</param>
    public void Refresh(HuntSettings settings, bool active, int activeRadius)
    {
        var clamped = (settings ?? HuntSettings.Default).Clamp();
        _radius.SetValueNoSignal(clamped.RadiusTiles);
        _hpThreshold.SetValueNoSignal(clamped.HpThresholdPercent);
        _mpThreshold.SetValueNoSignal(clamped.MpThresholdPercent);
        _toggleButton.Text = active ? HuntTexts.StopButton : HuntTexts.StartButton;
        _status.Text = active ? HuntTexts.Started(activeRadius) : HuntTexts.Stopped;
    }

    /// <summary>Abre ou fecha o painel.</summary>
    public void Toggle()
    {
        if (Visible)
        {
            Close();
            return;
        }

        Visible = true;
    }

    /// <summary>Fecha o painel.</summary>
    public void Close()
    {
        Visible = false;
    }

    private SpinBox AddSpin(GridContainer grid, string label, int min, int max, int step, string suffix)
    {
        grid.AddChild(new Label { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var spin = new SpinBox
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            Rounded = true,
            Suffix = suffix,
        };
        spin.ValueChanged += _ => NotifySettings();
        grid.AddChild(spin);
        return spin;
    }

    private void NotifySettings()
    {
        var settings = new HuntSettings(
            (int)_radius.Value, (int)_hpThreshold.Value, (int)_mpThreshold.Value).Clamp();
        SettingsChanged?.Invoke(settings);
    }
}
