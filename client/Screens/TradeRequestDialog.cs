using System;
using Godot;
using Valdren.Shared.Trade;

namespace Valdren.Client.Screens;

/// <summary>
/// Painel do pedido de troca recebido, no alto ao centro, logo abaixo do
/// lugar do convite de grupo: "&lt;nome&gt; quer trocar com você." com
/// Aceitar e Recusar. Some ao responder (<see cref="Answered"/>), quando a
/// cena principal o fecha (<see cref="Close"/>) e sozinho quando o prazo do
/// pedido passa (o servidor manda o <c>TradeClosed</c> com o motivo). Esc não
/// o fecha. Criado em código, sem cena; não conhece a rede. Ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>.
/// </summary>
public partial class TradeRequestDialog : PanelContainer
{
    /// <summary>
    /// Distância do topo da tela, em pixels: abaixo do painel do convite de
    /// grupo, para os dois não se cobrirem. PROVISÓRIO.
    /// </summary>
    public const int TopOffset = PartyInviteDialog.TopOffset + 80;

    /// <summary>Largura do painel, em pixels. PROVISÓRIO.</summary>
    public const int Width = PartyInviteDialog.Width;

    private Label _text = null!;
    private ulong _expiresAtMs;

    /// <summary>Clique em Aceitar (<c>true</c>) ou Recusar (<c>false</c>); o painel já fechou.</summary>
    public event Action<bool>? Answered;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;

        var content = new VBoxContainer { Name = "Content" };
        AddChild(content);
        _text = new Label
        {
            Name = "Text",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(Width - 16, 0),
        };
        content.AddChild(_text);

        var buttons = new HBoxContainer { Name = "Buttons", Alignment = BoxContainer.AlignmentMode.Center };
        content.AddChild(buttons);
        var accept = new Button { Text = TradeTexts.Accept, FocusMode = FocusModeEnum.None };
        accept.Pressed += () => Answer(true);
        buttons.AddChild(accept);
        var decline = new Button { Text = TradeTexts.Decline, FocusMode = FocusModeEnum.None };
        decline.Pressed += () => Answer(false);
        buttons.AddChild(decline);

        SetAnchorsPreset(LayoutPreset.CenterTop);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.End;
        OffsetLeft = -Width / 2f;
        OffsetRight = Width / 2f;
        OffsetTop = TopOffset;
        OffsetBottom = TopOffset;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        // O servidor expira o pedido e avisa; aqui o painel só some no prazo.
        if (Visible && Time.GetTicksMsec() >= _expiresAtMs)
        {
            Close();
        }
    }

    /// <summary>Mostra o pedido de <paramref name="requesterName"/>, que expira em <paramref name="expiresInSeconds"/>.</summary>
    public void ShowRequest(string requesterName, int expiresInSeconds)
    {
        _text.Text = TradeTexts.RequestReceived(requesterName);
        _expiresAtMs = Time.GetTicksMsec() + (ulong)(Math.Max(0, expiresInSeconds) * 1000L);
        Visible = true;
        ResetSize();
    }

    /// <summary>Esconde o painel, sem avisar nada.</summary>
    public void Close()
    {
        Visible = false;
    }

    private void Answer(bool accept)
    {
        if (!Visible)
        {
            return;
        }

        Close();
        Answered?.Invoke(accept);
    }
}
