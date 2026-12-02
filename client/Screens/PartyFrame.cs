using System;
using Godot;
using Valdren.Shared;
using Valdren.Shared.Chat;
using Valdren.Shared.Messages;
using Valdren.Shared.Parties;
using Valdren.Shared.Progression;

namespace Valdren.Client.Screens;

/// <summary>
/// Quadro do grupo, no canto superior esquerdo, escondido sem grupo: título,
/// uma linha por membro na ordem do <see cref="PartyState"/> (o próprio
/// incluído, marcado), com nome, marca do líder, classe, nível e barras de
/// vida e mana, e o botão de sair. Membro em outra zona mostra a zona e fica
/// esmaecido. Só desenha o <see cref="ClientPartyState"/>: clique esquerdo na
/// linha avisa <see cref="MemberClicked"/>; botão direito na linha de outro
/// membro, sendo o próprio o líder, abre o menu de passar a liderança e de
/// expulsar. Ver <c>docs/tecnico/interface-de-chat-e-grupo.md</c>.
/// </summary>
public partial class PartyFrame : PanelContainer
{
    /// <summary>Distância até as bordas da tela, em pixels. PROVISÓRIO.</summary>
    public const int Margin = 8;

    /// <summary>Largura do quadro, em pixels. PROVISÓRIO.</summary>
    public const int Width = 200;

    /// <summary>Tamanho das barras de vida e mana do quadro, em pixels. PROVISÓRIO.</summary>
    public static readonly Vector2 BarSize = new(180, 8);

    /// <summary>Transparência da linha de membro em outra zona. PROVISÓRIO.</summary>
    public const float OtherZoneAlpha = 0.5f;

    /// <summary>Tamanho da fonte da linha de classe e nível. PROVISÓRIO.</summary>
    public const int InfoFontSize = 12;

    private const int PromoteId = 1;
    private const int KickId = 2;

    private VBoxContainer _rows = null!;
    private PopupMenu _leaderMenu = null!;
    private int _menuMemberId;

    /// <summary>Clique esquerdo na linha de um membro (o próprio inclusive): o id da entidade.</summary>
    public event Action<int>? MemberClicked;

    /// <summary>"Passar a liderança" no menu do líder: o id da entidade do membro.</summary>
    public event Action<int>? PromoteRequested;

    /// <summary>"Expulsar do grupo" no menu do líder: o id da entidade do membro.</summary>
    public event Action<int>? KickRequested;

    /// <summary>Botão "Sair do grupo".</summary>
    public event Action? LeaveRequested;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        GetNode<Label>("Content/Title").Text = ChatClientTexts.PartyTitle;
        _rows = GetNode<VBoxContainer>("Content/Rows");

        var leave = GetNode<Button>("Content/LeaveButton");
        leave.Text = ChatClientTexts.LeaveParty;
        leave.FocusMode = FocusModeEnum.None;
        leave.Pressed += () => LeaveRequested?.Invoke();

        _leaderMenu = new PopupMenu { Name = "LeaderMenu" };
        _leaderMenu.AddItem(ChatClientTexts.Promote, PromoteId);
        _leaderMenu.AddItem(ChatClientTexts.Kick, KickId);
        _leaderMenu.IdPressed += OnLeaderMenu;
        AddChild(_leaderMenu);

        SetAnchorsPreset(LayoutPreset.TopLeft);
        GrowHorizontal = GrowDirection.End;
        GrowVertical = GrowDirection.End;
        OffsetLeft = Margin;
        OffsetTop = Margin;
        OffsetRight = Margin + Width;
        OffsetBottom = Margin;
        Visible = false;
    }

    /// <summary>
    /// Refaz as linhas com o estado atual; sem grupo, esconde o quadro.
    /// </summary>
    /// <param name="state">Estado do grupo como o servidor mandou.</param>
    /// <param name="selfId">Id da entidade do próprio jogador.</param>
    /// <param name="currentZoneId">Zona em que o próprio jogador está.</param>
    public void Refresh(ClientPartyState state, int? selfId, string? currentZoneId)
    {
        ArgumentNullException.ThrowIfNull(state);

        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        if (!state.InParty)
        {
            _leaderMenu.Hide();
            Visible = false;
            return;
        }

        var selfIsLeader = state.IsLeader(selfId);
        foreach (var member in state.Members)
        {
            _rows.AddChild(CreateRow(member, member.EntityId == selfId, member.EntityId == state.LeaderEntityId, selfIsLeader, currentZoneId));
        }

        // Sem ser mais o líder, ou sem o membro do menu, o menu aberto fecha.
        if (_leaderMenu.Visible && (!selfIsLeader || !state.IsMember(_menuMemberId)))
        {
            _leaderMenu.Hide();
        }

        Visible = true;
        ResetSize();
    }

    /// <summary>Esconde o quadro e o menu, sem linhas.</summary>
    public void Clear()
    {
        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        _leaderMenu.Hide();
        Visible = false;
    }

    private Control CreateRow(PartyMemberState member, bool isSelf, bool isLeader, bool selfIsLeader, string? currentZoneId)
    {
        var row = new VBoxContainer { MouseFilter = MouseFilterEnum.Stop };

        var name = member.Name ?? string.Empty;
        if (isLeader)
        {
            name += " " + ChatClientTexts.LeaderMark;
        }

        if (isSelf)
        {
            name += " " + ChatClientTexts.SelfMark;
        }

        row.AddChild(NewLabel(name, 0));

        var info = $"{ClientGameData.ClassDisplayName(member.ClassId ?? string.Empty)}, {PlayerMessages.PlayerLevel(member.Level)}";
        var otherZone = currentZoneId is not null && !string.Equals(member.ZoneId, currentZoneId, StringComparison.Ordinal);
        if (otherZone)
        {
            info += " " + ChatClientTexts.InOtherZone(ZoneDisplayNames.For(member.ZoneId ?? string.Empty));
        }

        row.AddChild(NewLabel(info, InfoFontSize));
        row.AddChild(NewBar(CombatHud.HpColor, member.HpPermille));
        row.AddChild(NewBar(CombatHud.MpColor, member.MpPermille));

        if (otherZone)
        {
            row.Modulate = new Color(1f, 1f, 1f, OtherZoneAlpha);
        }

        var memberId = member.EntityId;
        var canManage = selfIsLeader && !isSelf;
        row.GuiInput += @event =>
        {
            if (@event is not InputEventMouseButton { Pressed: true } click)
            {
                return;
            }

            if (click.ButtonIndex == MouseButton.Left)
            {
                MemberClicked?.Invoke(memberId);
                row.AcceptEvent();
            }
            else if (click.ButtonIndex == MouseButton.Right && canManage)
            {
                OpenLeaderMenu(memberId);
                row.AcceptEvent();
            }
        };

        return row;
    }

    private void OpenLeaderMenu(int memberId)
    {
        _menuMemberId = memberId;
        _leaderMenu.Position = (Vector2I)GetViewport().GetMousePosition();
        _leaderMenu.ResetSize();
        _leaderMenu.Popup();
    }

    private void OnLeaderMenu(long id)
    {
        switch (id)
        {
            case PromoteId:
                PromoteRequested?.Invoke(_menuMemberId);
                break;
            case KickId:
                KickRequested?.Invoke(_menuMemberId);
                break;
        }
    }

    private static Label NewLabel(string text, int fontSize)
    {
        var label = new Label
        {
            Text = text,
            ClipText = true,
            CustomMinimumSize = new Vector2(BarSize.X, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (fontSize > 0)
        {
            label.AddThemeFontSizeOverride("font_size", fontSize);
        }

        return label;
    }

    private static ProgressBar NewBar(Color fill, int permille)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Step = 0,
            ShowPercentage = false,
            CustomMinimumSize = BarSize,
            MouseFilter = MouseFilterEnum.Ignore,
            Value = HudFractions.FromPermille(permille),
        };
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = fill });
        bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = CombatHud.BarBackgroundColor });
        return bar;
    }
}
