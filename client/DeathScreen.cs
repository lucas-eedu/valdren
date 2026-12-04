using System;
using Godot;

namespace Valdren.Client;

/// <summary>
/// Tela de morte do próprio jogador, presa à janela: fundo escuro translúcido,
/// o título, a experiência perdida e o botão de renascer. O botão emite
/// <see cref="RespawnRequested"/> e fica desabilitado até a tela fechar (um
/// pedido por vez); a tela fecha na troca de zona do renascimento. Criada em
/// código, sem imagem. Começa escondida.
/// </summary>
public partial class DeathScreen : Control
{
    /// <summary>Cor do fundo. PROVISÓRIO: preto a 60 %.</summary>
    public static readonly Color BackgroundColor = new(0f, 0f, 0f, 0.6f);

    private Label _lostLabel = null!;
    private Button _respawnButton = null!;

    /// <summary>O jogador clicou em renascer.</summary>
    public event Action? RespawnRequested;

    public override void _Ready()
    {
        Visible = false;

        // Por cima do mundo, a tela pega o mouse: nada de clique no mundo morto.
        MouseFilter = MouseFilterEnum.Stop;
        // O nó já está na árvore com tamanho 0: zerar os offsets faz cobrir a
        // tela; SetAnchorsPreset manteria o tamanho 0 (#220).
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var background = new ColorRect { Color = BackgroundColor, MouseFilter = MouseFilterEnum.Ignore };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(center);

        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 12);
        center.AddChild(box);

        box.AddChild(new Label
        {
            Text = PlayerMessages.DeathTitle,
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        _lostLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(_lostLabel);

        _respawnButton = new Button { Text = PlayerMessages.RespawnButton };
        _respawnButton.Pressed += OnRespawnPressed;
        box.AddChild(_respawnButton);
    }

    /// <summary>Mostra a tela com o botão habilitado.</summary>
    public void Open()
    {
        _respawnButton.Disabled = false;
        Visible = true;
    }

    /// <summary>
    /// Mostra a experiência perdida. Pode chegar antes ou depois de
    /// <see cref="Open"/>; o texto fica até <see cref="Close"/>.
    /// </summary>
    public void SetExperienceLost(long amount)
    {
        _lostLabel.Text = PlayerMessages.ExperienceLost(amount);
    }

    /// <summary>Esconde a tela e apaga o texto da perda.</summary>
    public void Close()
    {
        Visible = false;
        _lostLabel.Text = string.Empty;
        _respawnButton.Disabled = false;
    }

    private void OnRespawnPressed()
    {
        if (_respawnButton.Disabled)
        {
            return;
        }

        _respawnButton.Disabled = true;
        RespawnRequested?.Invoke();
    }
}
