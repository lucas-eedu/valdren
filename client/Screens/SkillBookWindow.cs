using System;
using Godot;
using Valdren.Client.Interface;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;

namespace Valdren.Client.Screens;

/// <summary>
/// Livro de skills (tecla K; ver <c>docs/tecnico/barra-de-acao.md</c>): todas
/// as skills da classe em ordem de nível (<see cref="GameData.ClassSkills"/>).
/// As aprendidas podem ser arrastadas até um espaço da barra; as não
/// aprendidas ficam esmaecidas, com a dica "Aprenda com o mestre da classe." e
/// o nível. O botão "Teclas" troca a lista pelos 24 espaços com a tecla de
/// cada um: clicar num espaço e apertar uma tecla permitida a troca (se ela
/// já for de outro espaço, os dois trocam); tecla reservada mostra o aviso e
/// não muda nada; "Restaurar padrão" volta às teclas padrão. O mapa é gravado
/// pelo <see cref="KeymapPreferences"/> e avisado pelo <see cref="KeymapChanged"/>.
/// Criado em código, sem cena; 360×320 no centro. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-barra-de-acao.md</c>.
/// </summary>
public partial class SkillBookWindow : PanelContainer
{
    /// <summary>Tamanho da janela, em pixels. PROVISÓRIO.</summary>
    public static readonly Vector2 WindowSize = new(360, 320);

    /// <summary>Lado do ícone da skill na lista, em pixels. PROVISÓRIO.</summary>
    public const int IconSize = 32;

    /// <summary>Modulação da skill não aprendida. PROVISÓRIO.</summary>
    public static readonly Color NotLearnedModulate = new(1f, 1f, 1f, 0.4f);

    private VBoxContainer _skillList = null!;
    private ScrollContainer _skillScroll = null!;
    private Control _keysPanel = null!;
    private GridContainer _keysGrid = null!;
    private Label _keysHint = null!;
    private Button _keysButton = null!;
    private readonly Button[] _keyButtons = new Button[ActionBar.SlotCount];

    private GameData? _data;
    private string _classId = string.Empty;
    private ClientActionBar? _model;
    private ActionBarKeymap _keymap = new();

    // Espaço esperando a tecla nova; −1 fora da troca.
    private int _capturingSlot = -1;

    /// <summary>O mapa de teclas mudou (já gravado).</summary>
    public event Action<ActionBarKeymap>? KeymapChanged;

    /// <summary>Se a janela está esperando uma tecla nova (a cena principal não usa a tecla).</summary>
    public bool IsCapturingKey => _capturingSlot >= 0;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = WindowSize;

        var content = new VBoxContainer { Name = "Content" };
        AddChild(content);

        var header = new HBoxContainer { Name = "Header" };
        content.AddChild(header);
        header.AddChild(new Label
        {
            Text = ActionBarTexts.SkillBookTitle,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        });
        _keysButton = new Button { Text = ActionBarTexts.KeysButton };
        _keysButton.Pressed += ToggleKeysPanel;
        header.AddChild(_keysButton);
        var close = new Button { Text = ActionBarTexts.Close };
        close.Pressed += Close;
        header.AddChild(close);

        _skillScroll = new ScrollContainer
        {
            Name = "Skills",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        content.AddChild(_skillScroll);
        _skillList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _skillScroll.AddChild(_skillList);

        var keysPanel = new VBoxContainer { Name = "Keys", SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
        content.AddChild(keysPanel);
        _keysPanel = keysPanel;
        _keysHint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        keysPanel.AddChild(_keysHint);
        var keysScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        keysPanel.AddChild(keysScroll);
        _keysGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        keysScroll.AddChild(_keysGrid);
        for (var i = 0; i < _keyButtons.Length; i++)
        {
            var slot = i;
            var button = new Button { SizeFlagsHorizontal = SizeFlags.ExpandFill, ToggleMode = true };
            button.Pressed += () => BeginCapture(slot);
            _keysGrid.AddChild(button);
            _keyButtons[i] = button;
        }

        var restore = new Button { Text = ActionBarTexts.RestoreDefaults };
        restore.Pressed += RestoreDefaults;
        keysPanel.AddChild(restore);

        SetAnchorsPreset(LayoutPreset.Center);
        OffsetLeft = -WindowSize.X / 2f;
        OffsetRight = WindowSize.X / 2f;
        OffsetTop = -WindowSize.Y / 2f;
        OffsetBottom = WindowSize.Y / 2f;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Both;
        Visible = false;
    }

    /// <summary>Refaz a lista e as teclas com o estado atual (aberto ou não).</summary>
    public void Refresh(GameData? data, string classId, ClientActionBar? model, ActionBarKeymap keymap)
    {
        _data = data;
        _classId = classId ?? string.Empty;
        _model = model;
        _keymap = keymap ?? new ActionBarKeymap();
        RebuildSkills();
        RefreshKeys();
    }

    /// <summary>Abre ou fecha o livro.</summary>
    public void Toggle()
    {
        if (Visible)
        {
            Close();
            return;
        }

        RebuildSkills();
        RefreshKeys();
        Visible = true;
    }

    /// <summary>Fecha o livro (e sai da troca de tecla, sem mudar nada).</summary>
    public void Close()
    {
        _capturingSlot = -1;
        _skillScroll.Visible = true;
        _keysPanel.Visible = false;
        Visible = false;
    }

    public override void _Input(InputEvent @event)
    {
        // Na troca de tecla, a próxima tecla é do livro: nada chega ao jogo.
        if (_capturingSlot < 0 || !Visible || @event is not InputEventKey { Pressed: true } key || key.IsEcho())
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        if (key.PhysicalKeycode is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta)
        {
            // Só o modificador: continua esperando.
            return;
        }

        if (key.PhysicalKeycode == Key.Escape)
        {
            _capturingSlot = -1;
            RefreshKeys();
            return;
        }

        var name = ActionBarHud.KeyName(key.PhysicalKeycode);
        var check = key.ShiftPressed || key.CtrlPressed || key.AltPressed || key.MetaPressed
            ? ActionBarKeyCheck.NotAllowed
            : _keymap.TryAssign(_capturingSlot, name, out _);
        if (check != ActionBarKeyCheck.Allowed)
        {
            _keysHint.Text = ActionBarTexts.ReservedKey;
            return;
        }

        _capturingSlot = -1;
        KeymapPreferences.Save(_keymap);
        KeymapChanged?.Invoke(_keymap);
        RefreshKeys();
    }

    private void ToggleKeysPanel()
    {
        _capturingSlot = -1;
        var showKeys = !_keysPanel.Visible;
        _keysPanel.Visible = showKeys;
        _skillScroll.Visible = !showKeys;
        RefreshKeys();
    }

    private void BeginCapture(int slot)
    {
        _capturingSlot = slot;
        RefreshKeys();
        _keysHint.Text = ActionBarTexts.PressNewKey;
    }

    private void RestoreDefaults()
    {
        _capturingSlot = -1;
        _keymap.ResetToDefault();
        KeymapPreferences.Save(_keymap);
        KeymapChanged?.Invoke(_keymap);
        RefreshKeys();
    }

    private void RefreshKeys()
    {
        _keysHint.Text = _capturingSlot >= 0 ? ActionBarTexts.PressNewKey : string.Empty;
        for (var i = 0; i < _keyButtons.Length; i++)
        {
            _keyButtons[i].Text = ActionBarTexts.SlotKeyLine(i, ActionBarKeymap.Label(_keymap.KeyAt(i)));
            _keyButtons[i].ButtonPressed = i == _capturingSlot;
        }
    }

    private void RebuildSkills()
    {
        foreach (var child in _skillList.GetChildren())
        {
            _skillList.RemoveChild(child);
            child.QueueFree();
        }

        if (_data is null)
        {
            return;
        }

        foreach (var skill in _data.ClassSkills(_classId))
        {
            var learned = _model?.IsLearned(skill.Id) ?? false;
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
            var icon = new TextureRect
            {
                Texture = SkillIconTextures.Get(skill.Id),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = TextureFilterEnum.Nearest,
                CustomMinimumSize = new Vector2(IconSize, IconSize),
                MouseFilter = MouseFilterEnum.Stop,
                Modulate = learned ? Colors.White : NotLearnedModulate,
            };
            var text = new Label
            {
                Text = $"{skill.Name} — {ActionBarTexts.SkillLevel(skill.RequiredLevel)}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Modulate = learned ? Colors.White : NotLearnedModulate,
                MouseFilter = MouseFilterEnum.Stop,
            };

            if (learned)
            {
                // A skill aprendida vai à barra pelo arrastar nativo (ícone ou nome).
                var skillId = skill.Id;
                var texture = icon.Texture;
                icon.SetDragForwarding(
                    Callable.From<Vector2, Variant>(_ => StartSkillDrag(skillId, texture)),
                    Callable.From<Vector2, Variant, bool>((_, _) => false),
                    Callable.From<Vector2, Variant>((_, _) => { }));
                text.SetDragForwarding(
                    Callable.From<Vector2, Variant>(_ => StartSkillDrag(skillId, texture)),
                    Callable.From<Vector2, Variant, bool>((_, _) => false),
                    Callable.From<Vector2, Variant>((_, _) => { }));
            }
            else
            {
                var hint = $"{ActionBarTexts.LearnFromMaster}\n{ActionBarTexts.SkillLevel(skill.RequiredLevel)}";
                icon.TooltipText = hint;
                text.TooltipText = hint;
            }

            row.AddChild(icon);
            row.AddChild(text);
            _skillList.AddChild(row);
        }
    }

    /// <summary>Começa o arrastar de uma skill aprendida, com o ícone de prévia.</summary>
    private Variant StartSkillDrag(string skillId, Texture2D? texture)
    {
        var preview = new TextureRect
        {
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.Nearest,
            Size = new Vector2(IconSize, IconSize),
            Position = new Vector2(-IconSize / 2f, -IconSize / 2f),
        };
        var holder = new Control();
        holder.AddChild(preview);
        SetDragPreview(holder);
        return new Godot.Collections.Dictionary { [ActionBarSlotControl.SkillDragKey] = skillId };
    }
}
