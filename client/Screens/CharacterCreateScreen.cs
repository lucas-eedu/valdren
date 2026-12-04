using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Interface;
using Valdren.Shared.Messages;

namespace Valdren.Client.Screens;

/// <summary>
/// Criação de personagem em tela cheia, sobre o fundo da seleção, no estilo
/// da criação do Lineage 2: a classe à esquerda (um cartão por classe de
/// <c>data/classes.json</c>, com o selo de <see cref="ClassBadges"/>, e o
/// painel de <see cref="ClassOverview"/>), o boneco no centro (um
/// <see cref="LayeredCharacter"/> com o set inicial da classe e a aparência
/// escolhida, andando no lugar e girando pelas setas ou pelo arrasto), a
/// aparência à direita (as quatro opções com setas e "Aleatório") e o nome
/// embaixo, com o retorno ao vivo de <see cref="CharacterNameFeedback"/> e a
/// recusa de nome do servidor junto do campo. Sem dados válidos, mostra o
/// aviso e deixa Criar desabilitado. Enter no nome válido equivale a Criar;
/// Esc ou Voltar volta à lista sem enviar nada. Não conhece a rede: avisa a
/// cena principal pelos eventos.
/// </summary>
public partial class CharacterCreateScreen : Control
{
    /// <summary>
    /// PROVISÓRIO: ponto dos pés do boneco, em fração do tamanho do palco
    /// (centro horizontal; o corpo cabe acima e os botões de girar abaixo).
    /// </summary>
    public static readonly Vector2 PreviewFeetRatio = new(0.5f, 0.78f);

    /// <summary>PROVISÓRIO: pixels de tela de arrasto horizontal por passo do giro (um tile).</summary>
    public const float DragThresholdPixels = 32f;

    // PROVISÓRIO: tamanho do cartão de classe e da fonte do nome nele e do selo.
    private static readonly Vector2 ClassButtonSize = new(0, 52);
    private const int ClassButtonFontSize = 16;
    private const int BadgeFontSize = 16;

    // PROVISÓRIO: tamanho da fonte dos atributos no painel da classe.
    private const int StatFontSize = 14;

    // PROVISÓRIO: tamanho das setas da aparência.
    private static readonly Vector2 ArrowSize = new(36, 32);

    // Classes dos botões, no mesmo índice.
    private readonly List<ClassData> _classes = new();
    private readonly List<Button> _classButtons = new();

    // Uma linha por opção de aparência: as setas e o rótulo do nome.
    private readonly List<(AppearanceOption Option, Button Previous, Button Next, Label Value)> _lookRows = new();

    private readonly Random _random = new();

    private GameData? _data;
    private bool _hasGameData;

    private Control _stage = null!;
    private Node2D? _preview;
    private LayeredCharacter? _character;
    private Button _rotateLeftButton = null!;
    private Button _rotateRightButton = null!;
    private Label _className = null!;
    private Label _classRole = null!;
    private Label _classDescription = null!;
    private GridContainer _statsGrid = null!;
    private Label _weaponLabel = null!;
    private Label _skillsLabel = null!;
    private Button _randomButton = null!;
    private LineEdit _nameEdit = null!;
    private Label _nameFeedbackLabel = null!;
    private Button _createButton = null!;
    private Button _backButton = null!;
    private Label _noticeLabel = null!;

    private int _classIndex = -1;
    private CharacterLook _look = CharacterLookDefaults.Look;
    private bool _busy;
    private bool _nameRejected;

    private bool _dragging;
    private float _dragPixels;
    private int _dragAppliedSteps;

    /// <summary>Pedido de criação com o nome já validado, o id da classe e a aparência escolhida.</summary>
    public event Action<string, string, CharacterLook>? CreateRequested;

    /// <summary>Pedido de voltar à lista, sem criar.</summary>
    public event Action? BackRequested;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        _stage = GetNode<Control>("Stage");
        _rotateLeftButton = GetNode<Button>("Stage/RotateButtons/RotateLeftButton");
        _rotateRightButton = GetNode<Button>("Stage/RotateButtons/RotateRightButton");
        _className = GetNode<Label>("ClassColumn/Content/Details/Info/ClassName");
        _classRole = GetNode<Label>("ClassColumn/Content/Details/Info/ClassRole");
        _classDescription = GetNode<Label>("ClassColumn/Content/Details/Info/ClassDescription");
        _statsGrid = GetNode<GridContainer>("ClassColumn/Content/Details/Info/StatsGrid");
        _weaponLabel = GetNode<Label>("ClassColumn/Content/Details/Info/WeaponLabel");
        _skillsLabel = GetNode<Label>("ClassColumn/Content/Details/Info/SkillsLabel");
        _randomButton = GetNode<Button>("LookColumn/Content/RandomButton");
        _nameEdit = GetNode<LineEdit>("BottomBar/NameBox/NameRow/NameEdit");
        _nameFeedbackLabel = GetNode<Label>("BottomBar/NameBox/NameFeedbackLabel");
        _createButton = GetNode<Button>("BottomBar/CreateButton");
        _backButton = GetNode<Button>("BottomBar/BackButton");
        _noticeLabel = GetNode<Label>("NoticeLabel");

        // Textos num lugar só (PlayerMessages); a cena traz os mesmos para o editor.
        GetNode<Label>("TitleLabel").Text = PlayerMessages.CreateTitle;
        GetNode<Label>("ClassColumn/Content/Details/Info/StatsTitle").Text = PlayerMessages.ClassStatsTitle;
        GetNode<Label>("ClassColumn/Content/Details/Info/SkillsTitle").Text = PlayerMessages.StartingSkillsTitle;
        GetNode<Label>("BottomBar/NameBox/NameRow/NameLabel").Text = PlayerMessages.NameLabel;
        _rotateLeftButton.Text = PlayerMessages.PreviousArrow;
        _rotateRightButton.Text = PlayerMessages.NextArrow;
        _randomButton.Text = PlayerMessages.RandomLookButton;
        _createButton.Text = PlayerMessages.CreateButton;
        _backButton.Text = PlayerMessages.BackButton;
        _nameEdit.MaxLength = CharacterNameRules.MaxLength;

        _data = ClientGameData.Data;
        _hasGameData = _data is not null && _data.Classes.Count > 0;

        BuildClassButtons();
        BuildLookRows();

        if (_hasGameData)
        {
            // O boneco: a origem do nó é nos pés; anda no lugar para a prévia ser animada.
            _preview = new Node2D
            {
                Name = "Preview",
                Scale = new Vector2(CharacterListScreen.PreviewScale, CharacterListScreen.PreviewScale),
            };
            _stage.AddChild(_preview);
            _character = new LayeredCharacter { Name = "Character" };
            _preview.AddChild(_character);
        }

        _rotateLeftButton.Pressed += () => RotatePreview(-1);
        _rotateRightButton.Pressed += () => RotatePreview(1);
        _randomButton.Pressed += RandomizeLook;
        _nameEdit.TextChanged += _ => OnNameChanged();
        _nameEdit.TextSubmitted += _ => SubmitCreate();
        _createButton.Pressed += SubmitCreate;
        _backButton.Pressed += SubmitBack;
        _stage.GuiInput += OnStageInput;

        // O palco avisa depois de ter o tamanho novo.
        _stage.Resized += Relayout;

        ResetForm();
        Relayout();
    }

    public override void _Input(InputEvent @event)
    {
        // Antes do campo de texto, para o Esc voltar mesmo com o foco no nome.
        if (IsVisibleInTree() && @event.IsActionPressed("ui_cancel"))
        {
            SubmitBack();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// Abre a tela limpa: nome vazio, primeira classe, aparência padrão,
    /// boneco virado para baixo, sem aviso e com o foco no nome.
    /// </summary>
    public void Open()
    {
        Visible = true;
        ResetForm();
        _nameEdit.GrabFocus();
    }

    /// <summary>Troca o texto do aviso geral.</summary>
    public void SetNotice(string notice)
    {
        _noticeLabel.Text = notice;
    }

    /// <summary>
    /// Mostra a recusa do nome pelo servidor (nome em uso ou inválido) junto
    /// do campo, no lugar do retorno ao vivo, até o nome mudar.
    /// </summary>
    public void ShowNameRejected(string text)
    {
        _nameRejected = true;
        _nameFeedbackLabel.Text = text;
        if (IsVisibleInTree())
        {
            _nameEdit.GrabFocus();
        }
    }

    /// <summary>
    /// Trava ou libera a tela enquanto há pedido em curso. Criar fica
    /// desabilitado sem dados do jogo válidos ou com o nome inválido.
    /// </summary>
    public void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateButtons();
    }

    /// <summary>Volta tudo ao estado de abertura, sem mexer no foco.</summary>
    private void ResetForm()
    {
        _nameEdit.Text = string.Empty;
        _nameRejected = false;
        _look = CharacterLookDefaults.Look;
        EndDrag();
        _character?.SetFacing(SpriteFacing.Down);
        SelectClass(0);
        RefreshLookRows();
        UpdateNameFeedback();
        SetNotice(_hasGameData ? string.Empty : PlayerMessages.GameDataUnavailable);
        _busy = false;
        UpdateButtons();
    }

    /// <summary>Um cartão por classe, na ordem do arquivo, num grupo de botões.</summary>
    private void BuildClassButtons()
    {
        var box = GetNode<Container>("ClassColumn/Content/ClassButtons");
        var group = new ButtonGroup();
        foreach (var classData in _data?.Classes ?? Array.Empty<ClassData>())
        {
            var index = _classes.Count;
            var button = new Button
            {
                Name = "Class_" + classData.Id,
                ToggleMode = true,
                ButtonGroup = group,
                ThemeTypeVariation = "CharacterCard",
                CustomMinimumSize = ClassButtonSize,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                FocusMode = FocusModeEnum.All,
            };

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 8);
            row.SetAnchorsPreset(LayoutPreset.FullRect);
            row.OffsetLeft = 6;
            row.OffsetTop = 6;
            row.OffsetRight = -6;
            row.OffsetBottom = -6;
            button.AddChild(row);

            // O selo, montado como no cartão da seleção.
            var badgeInfo = ClassBadges.For(classData.Id);
            var badge = new PanelContainer
            {
                CustomMinimumSize = CharacterListScreen.BadgeSize,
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

            var name = new Label
            {
                Text = classData.Name,
                ThemeTypeVariation = "CharacterCardLabel",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
                ClipText = true,
            };
            name.AddThemeFontSizeOverride("font_size", ClassButtonFontSize);
            row.AddChild(name);

            button.Pressed += () => SelectClass(index);
            box.AddChild(button);
            _classes.Add(classData);
            _classButtons.Add(button);
        }
    }

    /// <summary>Uma linha por opção de aparência: rótulo e, abaixo, "‹", o nome e "›".</summary>
    private void BuildLookRows()
    {
        var rows = GetNode<VBoxContainer>("LookColumn/Content/Rows");
        AddLookRow(rows, "GenderRow", AppearanceOption.Gender, PlayerMessages.GenderLabel);
        AddLookRow(rows, "SkinRow", AppearanceOption.SkinTone, PlayerMessages.SkinToneLabel);
        AddLookRow(rows, "HairstyleRow", AppearanceOption.Hairstyle, PlayerMessages.HairstyleLabel);
        AddLookRow(rows, "HairColorRow", AppearanceOption.HairColor, PlayerMessages.HairColorLabel);
    }

    private void AddLookRow(VBoxContainer rows, string nodeName, AppearanceOption option, string labelText)
    {
        var row = new VBoxContainer { Name = nodeName, MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 2);
        row.AddChild(new Label { Name = "Label", Text = labelText });

        var picker = new HBoxContainer { Name = "Picker", MouseFilter = MouseFilterEnum.Ignore };
        picker.AddThemeConstantOverride("separation", 4);
        var previous = new Button { Name = "PreviousButton", Text = PlayerMessages.PreviousArrow, CustomMinimumSize = ArrowSize };
        var value = new Label
        {
            Name = "ValueLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
        };
        var next = new Button { Name = "NextButton", Text = PlayerMessages.NextArrow, CustomMinimumSize = ArrowSize };
        picker.AddChild(previous);
        picker.AddChild(value);
        picker.AddChild(next);
        row.AddChild(picker);
        rows.AddChild(row);

        previous.Pressed += () => StepLook(option, -1);
        next.Pressed += () => StepLook(option, 1);
        _lookRows.Add((option, previous, next, value));
    }

    /// <summary>Marca a classe do índice e refaz o painel e o boneco.</summary>
    private void SelectClass(int index)
    {
        if (_data is null || index < 0 || index >= _classes.Count)
        {
            ClearClassPanel();
            return;
        }

        _classIndex = index;
        for (var i = 0; i < _classButtons.Count; i++)
        {
            _classButtons[i].SetPressedNoSignal(i == index);
        }

        var classData = _classes[index];
        var overview = ClassOverview.For(classData, _data);
        _className.Text = overview.Name;
        _classRole.Text = overview.Role;
        _classDescription.Text = overview.Description;
        _classDescription.Visible = overview.Description.Length > 0;
        _weaponLabel.Text = PlayerMessages.WeaponLine(overview.Weapon);

        foreach (var child in _statsGrid.GetChildren())
        {
            _statsGrid.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var stat in overview.Stats)
        {
            _statsGrid.AddChild(CreateStatLabel(stat.Label, HorizontalAlignment.Left));
            _statsGrid.AddChild(CreateStatLabel(stat.Value, HorizontalAlignment.Right));
        }

        var skills = new List<string>();
        foreach (var skill in overview.StartingSkills)
        {
            skills.Add($"{skill.Name}: {skill.Description}");
        }

        _skillsLabel.Text = string.Join("\n\n", skills);
        RefreshPreview();
    }

    private void ClearClassPanel()
    {
        _classIndex = -1;
        _className.Text = string.Empty;
        _classRole.Text = string.Empty;
        _classDescription.Text = string.Empty;
        _weaponLabel.Text = string.Empty;
        _skillsLabel.Text = string.Empty;
    }

    private static Label CreateStatLabel(string text, HorizontalAlignment alignment)
    {
        var label = new Label { Text = text, HorizontalAlignment = alignment, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        label.AddThemeFontSizeOverride("font_size", StatFontSize);
        return label;
    }

    /// <summary>Uma seta da aparência: troca só aquela opção e refaz o boneco na hora.</summary>
    private void StepLook(AppearanceOption option, int delta)
    {
        if (_data is null || _busy)
        {
            return;
        }

        _look = LookPicker.Step(_look, option, delta, _data);
        RefreshLookRows();
        RefreshPreview();
    }

    /// <summary>"Aleatório": sorteia as quatro opções e refaz o boneco na hora.</summary>
    private void RandomizeLook()
    {
        if (_data is null || _busy)
        {
            return;
        }

        _look = LookPicker.Randomize(_data, _random);
        RefreshLookRows();
        RefreshPreview();
    }

    private void RefreshLookRows()
    {
        foreach (var (option, _, _, value) in _lookRows)
        {
            value.Text = _data is null ? string.Empty : LookPicker.NameOf(_look, option, _data);
        }
    }

    /// <summary>Refaz o boneco com o set inicial da classe marcada e a aparência escolhida.</summary>
    private void RefreshPreview()
    {
        if (_character is null || _data is null || _classIndex < 0)
        {
            return;
        }

        _character.SetAppearance(StartingAppearance.Slots(_classes[_classIndex], _data), _look);
        _character.SetMoving(true);
    }

    private void RotatePreview(int steps)
    {
        if (_character is null || steps == 0)
        {
            return;
        }

        _character.SetFacing(PreviewFacing.Rotate(_character.Facing, steps));
    }

    /// <summary>Arrasto com o botão esquerdo no palco: gira um passo a cada <see cref="DragThresholdPixels"/>.</summary>
    private void OnStageInput(InputEvent @event)
    {
        if (_character is null)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                if (button.Pressed)
                {
                    _dragging = true;
                    _dragPixels = 0f;
                    _dragAppliedSteps = 0;
                }
                else
                {
                    EndDrag();
                }

                _stage.AcceptEvent();
                break;

            case InputEventMouseMotion motion when _dragging:
                _dragPixels += motion.Relative.X;
                var steps = PreviewFacing.DragSteps(_dragPixels, DragThresholdPixels);
                RotatePreview(steps - _dragAppliedSteps);
                _dragAppliedSteps = steps;
                _stage.AcceptEvent();
                break;
        }
    }

    private void EndDrag()
    {
        _dragging = false;
        _dragPixels = 0f;
        _dragAppliedSteps = 0;
    }

    /// <summary>Põe os pés do boneco no ponto do palco, em pixel inteiro, no tamanho atual.</summary>
    private void Relayout()
    {
        if (_preview is null)
        {
            return;
        }

        var size = _stage.Size;
        if (size.X <= 0 || size.Y <= 0)
        {
            return;
        }

        _preview.Position = new Vector2(
            Mathf.Round(size.X * PreviewFeetRatio.X),
            Mathf.Round(size.Y * PreviewFeetRatio.Y));
    }

    private void OnNameChanged()
    {
        _nameRejected = false;
        UpdateNameFeedback();
        UpdateButtons();
    }

    private void UpdateNameFeedback()
    {
        if (!_nameRejected)
        {
            _nameFeedbackLabel.Text = CharacterNameFeedback.Text(CharacterNameFeedback.For(_nameEdit.Text));
        }
    }

    private bool NameIsValid() => CharacterNameFeedback.For(_nameEdit.Text) == NameFeedback.Valid;

    private void UpdateButtons()
    {
        var locked = _busy || !_hasGameData;
        _createButton.Disabled = locked || !NameIsValid();
        _backButton.Disabled = _busy;
        _randomButton.Disabled = locked;
        _rotateLeftButton.Disabled = locked;
        _rotateRightButton.Disabled = locked;
        _nameEdit.Editable = !_busy;
        foreach (var button in _classButtons)
        {
            button.Disabled = locked;
        }

        foreach (var (_, previous, next, _) in _lookRows)
        {
            previous.Disabled = locked;
            next.Disabled = locked;
        }
    }

    private void SubmitCreate()
    {
        if (_busy || !_hasGameData || _data is null || !IsVisibleInTree())
        {
            return;
        }

        var name = _nameEdit.Text.Trim();
        if (!CharacterNameRules.IsValid(name))
        {
            _nameRejected = false;
            UpdateNameFeedback();
            return;
        }

        if (_classIndex < 0 || _classIndex >= _classes.Count)
        {
            SelectClass(0);
            return;
        }

        if (!CharacterLooks.IsValid(_look, _data))
        {
            _look = CharacterLookDefaults.Look;
            RefreshLookRows();
            RefreshPreview();
            SetNotice(PlayerMessages.AppearanceReset);
            return;
        }

        CreateRequested?.Invoke(name, _classes[_classIndex].Id, _look);
    }

    private void SubmitBack()
    {
        if (_busy || !IsVisibleInTree())
        {
            return;
        }

        BackRequested?.Invoke();
    }
}
