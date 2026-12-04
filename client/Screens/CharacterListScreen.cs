using System;
using System.Collections.Generic;
using Godot;
using Valdren.Client.Interface;
using Valdren.Shared;
using Valdren.Shared.Appearance;
using Valdren.Shared.Interface;
using Valdren.Shared.Messages;

namespace Valdren.Client.Screens;

/// <summary>
/// Seleção de personagem em tela cheia, sobre o fundo da seleção: uma coluna
/// de cartões à direita (um por vaga da conta, de <see cref="CharacterSlots"/>,
/// com o selo da classe de <see cref="ClassBadges"/>, ou o "+" da vaga livre),
/// o personagem selecionado de pé no foco de luz da praça (um
/// <see cref="LayeredCharacter"/> em escala inteira, "respirando", com um fade
/// curto na troca) e a barra com "Voltar ao login" e "Entrar no mundo". Clique
/// ou foco num cartão seleciona; duplo clique, Enter ou "Entrar no mundo"
/// entram. Apagar abre uma confirmação em que o nome tem de ser digitado
/// (<see cref="DeleteConfirmation"/>). Mostra também o carregamento e a conta
/// sem personagens (um "+" grande no lugar do boneco). Não conhece a rede:
/// avisa a cena principal pelos eventos.
/// </summary>
public partial class CharacterListScreen : Control
{
    /// <summary>
    /// Ponto dos pés do boneco, em pixels de <c>fundo-selecao.png</c>.
    /// PROVISÓRIO: centro do foco de luz da praça, um pouco abaixo.
    /// </summary>
    public static readonly Vector2 FeetPoint = new(432, 336);

    /// <summary>Tamanho de <c>fundo-selecao.png</c>, em pixels.</summary>
    public const int BackdropWidth = 960;

    /// <summary>Tamanho de <c>fundo-selecao.png</c>, em pixels.</summary>
    public const int BackdropHeight = 540;

    /// <summary>PROVISÓRIO: escala inteira do boneco (o quadro de 64 px vira 192 px).</summary>
    public const int PreviewScale = 3;

    /// <summary>PROVISÓRIO: período da respiração, em segundos.</summary>
    public const double BreathSeconds = 2.4;

    /// <summary>PROVISÓRIO: estiramento máximo da respiração, um pixel na altura do corpo (46 px).</summary>
    public const float BreathStretch = 1f / 46f;

    /// <summary>PROVISÓRIO: fade de entrada do boneco na troca de personagem, em segundos.</summary>
    public const double SwapFadeSeconds = 0.2;

    /// <summary>PROVISÓRIO: tamanho do cartão (64 de altura para a coluna caber em 960×540, #240).</summary>
    public static readonly Vector2 CardSize = new(300, 64);

    /// <summary>PROVISÓRIO: tamanho do selo da classe no cartão.</summary>
    public static readonly Vector2 BadgeSize = new(40, 40);

    /// <summary>PROVISÓRIO: lado do "+" grande da conta sem personagens.</summary>
    public const float EmptyCreateSize = 160f;

    // PROVISÓRIO: tamanhos de fonte das linhas do cartão (nome, nível e classe, zona) e do "+".
    private const int CardNameFontSize = 16;
    private const int CardDetailFontSize = 13;
    private const int CardPlusFontSize = 32;
    private const int BadgeFontSize = 16;

    // Personagens da lista, na ordem dos cartões (sem nulos).
    private readonly List<CharacterSummary> _characters = new();

    // Cartões de personagem, no mesmo índice de _characters.
    private readonly List<Button> _cards = new();

    // Cartões de vaga livre.
    private readonly List<Button> _emptyCards = new();

    private ButtonGroup _cardGroup = new();

    private Control _stage = null!;
    private Node2D _preview = null!;
    private LayeredCharacter _character = null!;
    private Button _emptyCreateButton = null!;
    private VBoxContainer _cardBox = null!;
    private Label _infoLabel = null!;
    private Button _createButton = null!;
    private Button _deleteButton = null!;
    private Label _noticeLabel = null!;
    private Button _backButton = null!;
    private Button _enterButton = null!;
    private Control _deleteDialog = null!;
    private Label _deleteTextLabel = null!;
    private LineEdit _confirmEdit = null!;
    private Label _dialogNoticeLabel = null!;
    private Button _confirmDeleteButton = null!;
    private Button _cancelDeleteButton = null!;

    private int _selectedIndex = -1;
    private bool _busy;
    private bool _loading;
    private bool _dialogOpen;
    private string _deleteName = string.Empty;
    private double _breathElapsed;

    /// <summary>Pedido de entrada no mundo com o personagem escolhido.</summary>
    public event Action<string>? EnterRequested;

    /// <summary>Pedido de abrir a tela de criação.</summary>
    public event Action? CreateRequested;

    /// <summary>Pedido de apagar: nome do personagem e o nome digitado na confirmação.</summary>
    public event Action<string, string>? DeleteRequested;

    /// <summary>Pedido de fechar a conexão e voltar ao login.</summary>
    public event Action? BackRequested;

    /// <summary>Se o diálogo de apagar está aberto.</summary>
    public bool IsDeleteDialogOpen => _dialogOpen;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        _stage = GetNode<Control>("Stage");
        _emptyCreateButton = GetNode<Button>("EmptyCreateButton");
        _cardBox = GetNode<VBoxContainer>("CardColumn/Content/Cards");
        _infoLabel = GetNode<Label>("CardColumn/Content/InfoLabel");
        _createButton = GetNode<Button>("CardColumn/Content/Buttons/CreateButton");
        _deleteButton = GetNode<Button>("CardColumn/Content/Buttons/DeleteButton");
        _noticeLabel = GetNode<Label>("NoticeLabel");
        _backButton = GetNode<Button>("BottomBar/BackButton");
        _enterButton = GetNode<Button>("BottomBar/EnterButton");
        _deleteDialog = GetNode<Control>("DeleteDialog");
        _deleteTextLabel = GetNode<Label>("DeleteDialog/Content/TextLabel");
        _confirmEdit = GetNode<LineEdit>("DeleteDialog/Content/ConfirmEdit");
        _dialogNoticeLabel = GetNode<Label>("DeleteDialog/Content/DialogNoticeLabel");
        _confirmDeleteButton = GetNode<Button>("DeleteDialog/Content/Buttons/ConfirmButton");
        _cancelDeleteButton = GetNode<Button>("DeleteDialog/Content/Buttons/CancelButton");

        // Textos num lugar só (PlayerMessages); a cena traz os mesmos para o editor.
        GetNode<Label>("CardColumn/Content/TitleLabel").Text = PlayerMessages.CharactersTitle;
        GetNode<Label>("EmptyCreateButton/EmptyCreateLabel").Text = PlayerMessages.CreateCharacter;
        GetNode<Label>("DeleteDialog/Content/TitleLabel").Text = PlayerMessages.DeleteTitle;
        _createButton.Text = PlayerMessages.CreateButton;
        _deleteButton.Text = PlayerMessages.DeleteButton;
        _backButton.Text = PlayerMessages.BackToLogin;
        _enterButton.Text = PlayerMessages.EnterWorld;
        _confirmDeleteButton.Text = PlayerMessages.DeleteButton;
        _cancelDeleteButton.Text = PlayerMessages.CancelButton;
        _confirmEdit.MaxLength = CharacterNameRules.MaxLength;
        _emptyCreateButton.CustomMinimumSize = new Vector2(EmptyCreateSize, EmptyCreateSize);
        _emptyCreateButton.Size = _emptyCreateButton.CustomMinimumSize;

        // O boneco: a origem do nó é nos pés, então a escala Y da respiração não tira os pés do chão.
        _preview = new Node2D { Name = "Preview", Scale = new Vector2(PreviewScale, PreviewScale), Visible = false };
        _stage.AddChild(_preview);
        _character = new LayeredCharacter { Name = "Character" };
        _preview.AddChild(_character);
        _character.SetFacing(SpriteFacing.Down);

        _enterButton.Pressed += SubmitEnter;
        _createButton.Pressed += SubmitCreate;
        _emptyCreateButton.Pressed += SubmitCreate;
        _deleteButton.Pressed += OpenDeleteDialog;
        _backButton.Pressed += () =>
        {
            if (!_busy && !_dialogOpen)
            {
                BackRequested?.Invoke();
            }
        };
        _confirmEdit.TextChanged += _ => UpdateDialogButtons();
        _confirmEdit.TextSubmitted += _ => SubmitDelete();
        _confirmDeleteButton.Pressed += SubmitDelete;
        _cancelDeleteButton.Pressed += CancelDeleteDialog;

        // O palco avisa depois de ter o tamanho novo; a raiz avisaria antes.
        _stage.Resized += Relayout;
        Relayout();
        UpdateButtons();
    }

    public override void _Process(double delta)
    {
        if (!_preview.Visible || !IsVisibleInTree())
        {
            return;
        }

        // Respiração: a escala Y vai de 1 a 1 + BreathStretch, em seno.
        _breathElapsed = (_breathElapsed + delta) % BreathSeconds;
        var phase = (float)(_breathElapsed / BreathSeconds * Math.Tau);
        _character.Scale = new Vector2(1f, 1f + BreathStretch * (0.5f - 0.5f * MathF.Cos(phase)));
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsVisibleInTree() || @event is not InputEventKey { Pressed: true } key || key.IsEcho())
        {
            return;
        }

        // Esc fecha o diálogo de apagar, antes do campo de texto.
        if (_dialogOpen)
        {
            if (key.Keycode == Key.Escape)
            {
                CancelDeleteDialog();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        // Enter entra no mundo antes do ui_accept do cartão em foco (que só o reselecionaria).
        // Com o foco em outro botão (Voltar, Apagar, Criar, vaga livre), o ui_accept dele segue.
        if (key.Keycode is Key.Enter or Key.KpEnter && !_busy && SelectedName() is not null && EnterOwnsFocus())
        {
            SubmitEnter();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Mostra a tela com o aviso; o diálogo de apagar começa fechado.</summary>
    public void Open(string notice)
    {
        Visible = true;
        CloseDeleteDialog();
        SetNotice(notice);
        UpdateButtons();
        FocusSelected();
    }

    /// <summary>Troca o texto do aviso (resposta do servidor ou espera).</summary>
    public void SetNotice(string notice)
    {
        _noticeLabel.Text = notice;
    }

    /// <summary>Trava ou libera a tela enquanto há pedido em curso.</summary>
    public void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateButtons();
        if (!busy)
        {
            FocusSelected();
        }
    }

    /// <summary>
    /// Estado de carregando: sem cartões nem boneco, com o aviso de
    /// carregamento e tudo travado até a lista chegar.
    /// </summary>
    public void ShowLoading()
    {
        CloseDeleteDialog();
        ClearCards();
        _loading = true;
        _preview.Visible = false;
        _emptyCreateButton.Visible = false;
        _infoLabel.Text = PlayerMessages.LoadingCharacters;
        SetBusy(true);
    }

    /// <summary>
    /// Refaz os cartões e seleciona o personagem de
    /// <see cref="CharacterSelection.InitialIndex"/>: o pedido
    /// (<paramref name="requested"/>, o recém-criado), senão o último usado
    /// (<paramref name="lastUsed"/>), senão o primeiro.
    /// </summary>
    public void SetCharacters(IReadOnlyList<CharacterSummary?>? characters, string? requested, string? lastUsed)
    {
        CloseDeleteDialog();
        ClearCards();
        _loading = false;

        foreach (var character in characters ?? [])
        {
            if (character is not null)
            {
                _characters.Add(character);
            }
        }

        foreach (var slot in CharacterSlots.Build(_characters, CharacterNameRules.MaxCharactersPerAccount))
        {
            if (slot.Character is { } character)
            {
                var card = CreateCharacterCard(character, _cards.Count);
                _cards.Add(card);
                _cardBox.AddChild(card);
            }
            else
            {
                var card = CreateEmptyCard();
                _emptyCards.Add(card);
                _cardBox.AddChild(card);
            }
        }

        if (_characters.Count == 0)
        {
            _infoLabel.Text = PlayerMessages.NoCharacters;
        }
        else if (_characters.Count >= CharacterNameRules.MaxCharactersPerAccount)
        {
            _infoLabel.Text = PlayerMessages.CharacterLimitInList;
        }
        else
        {
            _infoLabel.Text = string.Empty;
        }

        var index = CharacterSelection.InitialIndex(_characters, requested, lastUsed);
        if (index >= 0)
        {
            Select(index, force: true);
        }
        else
        {
            ShowEmptyAccount();
        }

        UpdateButtons();
        FocusSelected();
    }

    /// <summary>Mostra a recusa do apagar no diálogo, que continua aberto.</summary>
    public void ShowDeleteError(string text)
    {
        if (!_dialogOpen)
        {
            return;
        }

        _dialogNoticeLabel.Text = text;
        _confirmEdit.GrabFocus();
    }

    /// <summary>Fecha o diálogo de apagar sem enviar nada e destrava os cartões.</summary>
    public void CloseDeleteDialog()
    {
        var wasOpen = _dialogOpen;
        _dialogOpen = false;
        _deleteName = string.Empty;
        _deleteDialog.Visible = false;
        _confirmEdit.Text = string.Empty;
        _dialogNoticeLabel.Text = string.Empty;
        UpdateButtons();
        if (wasOpen)
        {
            FocusSelected();
        }
    }

    /// <summary>Apaga os cartões e a seleção.</summary>
    private void ClearCards()
    {
        foreach (var card in _cards)
        {
            _cardBox.RemoveChild(card);
            card.QueueFree();
        }

        foreach (var card in _emptyCards)
        {
            _cardBox.RemoveChild(card);
            card.QueueFree();
        }

        _cards.Clear();
        _emptyCards.Clear();
        _characters.Clear();
        _cardGroup = new ButtonGroup();
        _selectedIndex = -1;
    }

    /// <summary>Conta sem personagens: o "+" grande no lugar do boneco.</summary>
    private void ShowEmptyAccount()
    {
        _selectedIndex = -1;
        _preview.Visible = false;
        _emptyCreateButton.Visible = true;
        Relayout();
    }

    /// <summary>
    /// Seleciona o personagem do índice: marca o cartão e troca o boneco, com
    /// o fade curto. Fora de <paramref name="force"/>, nada muda com a tela
    /// travada ou com o mesmo personagem já selecionado.
    /// </summary>
    private void Select(int index, bool force = false)
    {
        if (index < 0 || index >= _characters.Count)
        {
            return;
        }

        if (!force && (IsLocked() || index == _selectedIndex))
        {
            // Mantém o cartão marcado coerente com a seleção atual.
            MarkSelectedCard();
            return;
        }

        _selectedIndex = index;
        MarkSelectedCard();

        var summary = _characters[index];
        _character.SetAppearance(summary.VisibleEquipment, summary.Look);
        _character.SetFacing(SpriteFacing.Down);
        _emptyCreateButton.Visible = false;
        _preview.Visible = true;
        Relayout();
        ScreenFade.FadeIn(_character, SwapFadeSeconds);
        UpdateButtons();
    }

    /// <summary>Enter é da tela quando nada tem foco, ou o foco está num cartão de personagem ou no Entrar.</summary>
    private bool EnterOwnsFocus()
    {
        var owner = GetViewport().GuiGetFocusOwner();
        return owner is null || owner == _enterButton || (owner is Button button && _cards.Contains(button));
    }

    private void MarkSelectedCard()
    {
        for (var i = 0; i < _cards.Count; i++)
        {
            _cards[i].SetPressedNoSignal(i == _selectedIndex);
        }
    }

    /// <summary>Põe os pés do boneco (e o "+" grande) no ponto do foco de luz, no tamanho atual.</summary>
    private void Relayout()
    {
        var width = (int)_stage.Size.X;
        var height = (int)_stage.Size.Y;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var (x, y) = BackdropScale.MapPoint(width, height, BackdropWidth, BackdropHeight, FeetPoint.X, FeetPoint.Y);
        var feet = new Vector2(Mathf.Round(x), Mathf.Round(y));
        _preview.Position = feet;
        _emptyCreateButton.Position = feet - new Vector2(EmptyCreateSize / 2f, EmptyCreateSize);
    }

    /// <summary>Tela travada: pedido em curso, carregando ou diálogo de apagar aberto.</summary>
    private bool IsLocked() => _busy || _loading || _dialogOpen;

    private void UpdateButtons()
    {
        var locked = IsLocked();
        var hasSelection = SelectedName() is not null;
        _enterButton.Disabled = locked || !hasSelection;
        _deleteButton.Disabled = locked || !hasSelection;
        _createButton.Disabled = locked || _characters.Count >= CharacterNameRules.MaxCharactersPerAccount;
        _emptyCreateButton.Disabled = locked;
        _backButton.Disabled = _busy || _dialogOpen;
        foreach (var card in _cards)
        {
            card.Disabled = locked;
        }

        foreach (var card in _emptyCards)
        {
            card.Disabled = locked;
        }

        UpdateDialogButtons();
    }

    private void UpdateDialogButtons()
    {
        _confirmDeleteButton.Disabled = _busy || !DeleteConfirmation.Matches(_deleteName, _confirmEdit.Text);
        _cancelDeleteButton.Disabled = _busy;
        _confirmEdit.Editable = !_busy;
    }

    /// <summary>Põe o foco no cartão selecionado (ou no "+" grande), se a tela estiver visível e livre.</summary>
    private void FocusSelected()
    {
        if (!IsVisibleInTree() || IsLocked())
        {
            return;
        }

        if (_selectedIndex >= 0 && _selectedIndex < _cards.Count)
        {
            _cards[_selectedIndex].GrabFocus();
        }
        else if (_emptyCreateButton.Visible)
        {
            _emptyCreateButton.GrabFocus();
        }
    }

    private string? SelectedName() =>
        _selectedIndex >= 0 && _selectedIndex < _characters.Count ? _characters[_selectedIndex].Name : null;

    private void SubmitEnter()
    {
        if (IsLocked() || !IsVisibleInTree() || SelectedName() is not { } name)
        {
            return;
        }

        EnterRequested?.Invoke(name);
    }

    private void SubmitCreate()
    {
        if (!IsLocked() && IsVisibleInTree() && _characters.Count < CharacterNameRules.MaxCharactersPerAccount)
        {
            CreateRequested?.Invoke();
        }
    }

    /// <summary>Apagar: abre a confirmação com o nome do selecionado, o campo vazio e o foco nele.</summary>
    private void OpenDeleteDialog()
    {
        if (IsLocked() || SelectedName() is not { } name)
        {
            return;
        }

        _deleteName = name;
        _dialogOpen = true;
        _deleteTextLabel.Text = PlayerMessages.DeleteConfirmText(name);
        _confirmEdit.Text = string.Empty;
        _dialogNoticeLabel.Text = string.Empty;
        _deleteDialog.Visible = true;
        ScreenFade.FadeIn(_deleteDialog, ScreenFade.FadeSeconds);
        UpdateButtons();
        _confirmEdit.GrabFocus();
    }

    /// <summary>Cancelar ou Esc: fecha sem enviar, a não ser com o pedido já em curso.</summary>
    private void CancelDeleteDialog()
    {
        if (_busy)
        {
            return;
        }

        CloseDeleteDialog();
    }

    /// <summary>Confirmar: só com o nome digitado conferindo e sem pedido em curso.</summary>
    private void SubmitDelete()
    {
        var typed = _confirmEdit.Text;
        if (!_dialogOpen || _busy || !DeleteConfirmation.Matches(_deleteName, typed))
        {
            return;
        }

        _dialogNoticeLabel.Text = string.Empty;
        DeleteRequested?.Invoke(_deleteName, typed);
    }

    /// <summary>Cartão de personagem: selo da classe, nome, "Nível N · Classe" e zona.</summary>
    private Button CreateCharacterCard(CharacterSummary character, int index)
    {
        var card = CreateCardButton();
        card.ToggleMode = true;
        card.ButtonGroup = _cardGroup;

        var row = CreateCardRow(card);

        var badgeInfo = ClassBadges.For(character.ClassId);
        var badge = new PanelContainer
        {
            CustomMinimumSize = BadgeSize,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        badge.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Color.FromHtml(badgeInfo.Color) });
        var abbreviation = new Label
        {
            Text = badgeInfo.Abbreviation,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        abbreviation.AddThemeColorOverride("font_color", Color.FromHtml(ClassBadges.TextColor));
        abbreviation.AddThemeFontSizeOverride("font_size", BadgeFontSize);
        badge.AddChild(abbreviation);
        row.AddChild(badge);

        var lines = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(CreateCardLabel(character.Name, CardNameFontSize));
        lines.AddChild(CreateCardLabel(
            PlayerMessages.LevelAndClass(character.Level, ClientGameData.ClassDisplayName(character.ClassId ?? string.Empty)),
            CardDetailFontSize));
        lines.AddChild(CreateCardLabel(ZoneDisplayNames.For(character.ZoneId), CardDetailFontSize));
        row.AddChild(lines);

        // Foco (inclusive pelas setas) ou clique selecionam; duplo clique entra no mundo.
        card.FocusEntered += () => Select(index);
        card.Pressed += () => Select(index);
        card.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton { DoubleClick: true, ButtonIndex: MouseButton.Left, Pressed: true })
            {
                Select(index);
                SubmitEnter();
                card.AcceptEvent();
            }
        };

        return card;
    }

    /// <summary>Cartão de vaga livre: "+" e "Vaga livre"; o clique abre a criação.</summary>
    private Button CreateEmptyCard()
    {
        var card = CreateCardButton();
        var row = CreateCardRow(card);

        var plus = CreateCardLabel("+", CardPlusFontSize);
        plus.CustomMinimumSize = BadgeSize;
        plus.HorizontalAlignment = HorizontalAlignment.Center;
        plus.VerticalAlignment = VerticalAlignment.Center;
        plus.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(plus);

        var text = CreateCardLabel(PlayerMessages.FreeSlot, CardNameFontSize);
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(text);

        card.Pressed += SubmitCreate;
        return card;
    }

    private static Button CreateCardButton() => new()
    {
        CustomMinimumSize = CardSize,
        ThemeTypeVariation = "CharacterCard",
        FocusMode = FocusModeEnum.All,
    };

    /// <summary>Linha do conteúdo do cartão, presa às bordas do botão com as margens do conteúdo.</summary>
    private static HBoxContainer CreateCardRow(Button card)
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        row.SetAnchorsPreset(LayoutPreset.FullRect);
        row.OffsetLeft = 12;
        row.OffsetTop = 4;
        row.OffsetRight = -12;
        row.OffsetBottom = -4;
        card.AddChild(row);
        return row;
    }

    private static Label CreateCardLabel(string text, int fontSize)
    {
        var label = new Label
        {
            Text = text,
            ThemeTypeVariation = "CharacterCardLabel",
            MouseFilter = MouseFilterEnum.Ignore,
            ClipText = true,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }
}
