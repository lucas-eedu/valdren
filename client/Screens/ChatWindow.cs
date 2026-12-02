using System;
using Godot;
using Valdren.Shared.Chat;

namespace Valdren.Client.Screens;

/// <summary>
/// Janela de chat, no canto inferior esquerdo, acima das barras do jogador:
/// o histórico do <see cref="ChatLog"/> (uma cor por tipo de linha) e a caixa
/// de digitação, escondida fora da digitação. O texto entra no histórico só
/// como texto puro (<see cref="RichTextLabel.AddText"/>, sem BBCode), para
/// nome ou texto de jogador não virar formatação. Não conhece a rede: a linha
/// enviada sai pelo <see cref="LineSubmitted"/> e a cena principal a
/// interpreta (<see cref="ChatCommandParser"/>). Enquanto digita, Enter envia,
/// Esc cancela e Tab é ignorado, todos tratados aqui antes do resto do jogo.
/// Ver <c>docs/tecnico/interface-de-chat-e-grupo.md</c>; valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-chat-e-grupo.md</c>.
/// </summary>
public partial class ChatWindow : VBoxContainer
{
    /// <summary>Largura da janela, em pixels. PROVISÓRIO.</summary>
    public const int Width = 380;

    /// <summary>Altura do histórico, em pixels. PROVISÓRIO.</summary>
    public const int HistoryHeight = 160;

    /// <summary>
    /// Altura reservada às barras do jogador do <see cref="CombatHud"/> (nível
    /// e três barras), em pixels. PROVISÓRIO.
    /// </summary>
    public const int PlayerBarsHeight = 96;

    /// <summary>Folga do tamanho da caixa além do texto, para o prefixo do comando; o limite real é o do parser. PROVISÓRIO.</summary>
    public const int InputSlack = 32;

    /// <summary>Cor das linhas do canal local. PROVISÓRIO: branco.</summary>
    public static readonly Color LocalColor = Color.FromHtml("#ffffff");

    /// <summary>Cor das linhas do canal do grupo. PROVISÓRIO: azul claro.</summary>
    public static readonly Color PartyColor = Color.FromHtml("#60c0ff");

    /// <summary>Cor das mensagens de sistema. PROVISÓRIO: amarelo dos marcadores de missão.</summary>
    public static readonly Color SystemColor = Color.FromHtml("#f0d040");

    /// <summary>Cor dos avisos e recusas. PROVISÓRIO: laranja-avermelhado.</summary>
    public static readonly Color NoticeColor = Color.FromHtml("#ff7060");

    /// <summary>Fundo do histórico. PROVISÓRIO: preto translúcido.</summary>
    public static readonly Color HistoryBackground = new(0f, 0f, 0f, 0.35f);

    private RichTextLabel _history = null!;
    private LineEdit _input = null!;

    /// <summary>Enter na digitação: a linha como foi digitada (a caixa já fechou).</summary>
    public event Action<string>? LineSubmitted;

    /// <summary>Se a caixa de digitação está aberta.</summary>
    public bool IsTyping => _input.Visible;

    /// <summary>Cor de cada tipo de linha.</summary>
    public static Color ColorFor(ChatLineKind kind) => kind switch
    {
        ChatLineKind.Party => PartyColor,
        ChatLineKind.System => SystemColor,
        ChatLineKind.Notice => NoticeColor,
        _ => LocalColor,
    };

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _history = GetNode<RichTextLabel>("History");
        _input = GetNode<LineEdit>("Input");

        _history.BbcodeEnabled = false;
        _history.ScrollFollowing = true;
        _history.MouseFilter = MouseFilterEnum.Ignore;
        _history.FocusMode = FocusModeEnum.None;
        _history.CustomMinimumSize = new Vector2(Width, HistoryHeight);
        _history.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = HistoryBackground });

        _input.MaxLength = ChatRules.MaxLength + InputSlack;
        _input.CustomMinimumSize = new Vector2(Width, 0);
        _input.Visible = false;

        SetAnchorsPreset(LayoutPreset.BottomLeft);
        GrowHorizontal = GrowDirection.End;
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = CombatHud.Margin;
        OffsetRight = CombatHud.Margin + Width;
        OffsetBottom = -(CombatHud.Margin + PlayerBarsHeight + CombatHud.Margin);
        OffsetTop = OffsetBottom;
    }

    public override void _Input(InputEvent @event)
    {
        // Só enquanto digita, e antes de qualquer outro tratamento: Enter, Esc e
        // Tab não chegam à caixa nem às teclas do jogo.
        if (!IsTyping || @event is not InputEventKey { Pressed: true } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Enter:
            case Key.KpEnter:
                var text = _input.Text;
                CancelInput();
                LineSubmitted?.Invoke(text);
                break;
            case Key.Escape:
                CancelInput();
                break;
            case Key.Tab:
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>Abre a caixa de digitação, vazia, com o foco nela.</summary>
    public void OpenInput()
    {
        _input.Text = string.Empty;
        _input.Visible = true;
        _input.GrabFocus();
    }

    /// <summary>Limpa e fecha a caixa, devolvendo o foco ao jogo.</summary>
    public void CancelInput()
    {
        _input.Text = string.Empty;
        _input.ReleaseFocus();
        _input.Visible = false;
    }

    /// <summary>Refaz o histórico com as linhas do registro, rolando até a última.</summary>
    public void Refresh(ChatLog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        _history.Clear();
        var lines = log.Lines;
        for (var i = 0; i < lines.Count; i++)
        {
            if (i > 0)
            {
                _history.Newline();
            }

            _history.PushColor(ColorFor(lines[i].Kind));
            _history.AddText(ChatDisplay.Format(lines[i]));
            _history.Pop();
        }

        if (lines.Count > 0)
        {
            _history.ScrollToLine(_history.GetLineCount() - 1);
        }
    }
}
