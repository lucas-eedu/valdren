using System;
using Godot;
using Valdren.Shared.Chat;

namespace Valdren.Client.Screens;

/// <summary>
/// Painel do convite de grupo recebido, no alto ao centro, abaixo do quadro
/// do alvo: "&lt;nome&gt; convida você para o grupo." com Aceitar e Recusar.
/// Some ao responder (<see cref="Answered"/>), quando a cena principal o fecha
/// (<see cref="Close"/>) e sozinho quando o prazo do convite passa
/// (<see cref="TimedOut"/>). Esc não o fecha. Não conhece a rede. Ver
/// <c>docs/tecnico/interface-de-chat-e-grupo.md</c>.
/// </summary>
public partial class PartyInviteDialog : PanelContainer
{
    /// <summary>
    /// Distância do topo da tela, em pixels: abaixo do quadro do alvo do
    /// <see cref="CombatHud"/> (nome, nível e barra). PROVISÓRIO.
    /// </summary>
    public const int TopOffset = CombatHud.Margin + 80;

    /// <summary>Largura do painel, em pixels. PROVISÓRIO.</summary>
    public const int Width = 320;

    private Label _text = null!;
    private ulong _expiresAtMs;

    /// <summary>Clique em Aceitar (<c>true</c>) ou Recusar (<c>false</c>); o painel já fechou.</summary>
    public event Action<bool>? Answered;

    /// <summary>O prazo do convite passou; o painel já fechou.</summary>
    public event Action? TimedOut;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _text = GetNode<Label>("Content/Text");

        var accept = GetNode<Button>("Content/Buttons/AcceptButton");
        accept.Text = ChatClientTexts.Accept;
        accept.FocusMode = FocusModeEnum.None;
        accept.Pressed += () => Answer(true);

        var decline = GetNode<Button>("Content/Buttons/DeclineButton");
        decline.Text = ChatClientTexts.Decline;
        decline.FocusMode = FocusModeEnum.None;
        decline.Pressed += () => Answer(false);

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
        if (Visible && Time.GetTicksMsec() >= _expiresAtMs)
        {
            Close();
            TimedOut?.Invoke();
        }
    }

    /// <summary>Mostra o convite de <paramref name="inviterName"/>, que expira em <paramref name="expiresInSeconds"/>.</summary>
    public void ShowInvite(string inviterName, int expiresInSeconds)
    {
        _text.Text = ChatClientTexts.InviteReceived(inviterName);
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
