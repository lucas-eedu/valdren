using System;
using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Interface;
using Valdren.Shared.Quests;

namespace Valdren.Client.Screens;

/// <summary>
/// Painel da missão atual, logo abaixo do minimapa, no canto inferior direito
/// (#234; substitui o rastreador do alto à direita). Mostra só a
/// <see cref="ClientQuestState.Current"/>: o nome (1 linha, com reticências)
/// e o próximo passo (<see cref="QuestTexts.NextStep"/>, até 2 linhas). Sem
/// missão ativa, fica escondido. Continua visível quando a tecla M esconde o
/// minimapa. Só o bloco da missão pega o mouse: o duplo clique nele avisa a
/// cena principal pelo <see cref="QuestActivated"/> (caminhada automática); o
/// resto deixa o clique passar para o mundo. Ver
/// <c>docs/tecnico/interface-de-missoes.md</c> e <c>docs/tecnico/minimapa.md</c>.
/// </summary>
public partial class QuestTracker : PanelContainer
{
    /// <summary>Duplo clique no bloco da missão: o id da missão.</summary>
    public event Action<string>? QuestActivated;

    /// <summary>Cor do nome da missão. PROVISÓRIO: amarelo dos marcadores.</summary>
    public static readonly Color TitleColor = Color.FromHtml("#f0d040");

    /// <summary>Tamanho da fonte do nome da missão. PROVISÓRIO: 14, para nome e 2 linhas caberem em 60 px.</summary>
    public const int TitleFontSize = 14;

    /// <summary>Tamanho da fonte do próximo passo. PROVISÓRIO: 12.</summary>
    public const int LineFontSize = 12;

    /// <summary>Linhas visíveis do próximo passo. PROVISÓRIO: 2.</summary>
    public const int StepMaxLines = 2;

    /// <summary>Fundo do painel. PROVISÓRIO: preto a 50 %.</summary>
    public static readonly Color BackgroundColor = new(0f, 0f, 0f, 0.5f);

    /// <summary>Folga interna do painel, em pixels. PROVISÓRIO: 4.</summary>
    public const int Padding = 4;

    private VBoxContainer _content = null!;
    private Label _title = null!;
    private Label _step = null!;
    private string? _questId;

    /// <summary>Se há missão para mostrar (o último <see cref="Refresh"/> teve missão ativa).</summary>
    public bool HasQuests { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = BackgroundColor,
            ContentMarginLeft = Padding,
            ContentMarginRight = Padding,
            ContentMarginTop = Padding,
            ContentMarginBottom = Padding,
        });

        var layout = MinimapLayout.For(ActionBarHud.BaseWidth, ActionBarHud.BaseHeight);
        Minimap.AnchorToBottomRight(this, layout.QuestPanel);

        // O bloco da missão é o único pedaço que pega o mouse.
        _content = GetNode<VBoxContainer>("Content");
        _content.MouseFilter = MouseFilterEnum.Stop;
        _content.MouseDefaultCursorShape = CursorShape.PointingHand;
        _content.AddThemeConstantOverride("separation", 0);
        _content.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, DoubleClick: true, ButtonIndex: MouseButton.Left }
                && _questId is { } questId)
            {
                _content.AcceptEvent();
                QuestActivated?.Invoke(questId);
            }
        };

        _title = new Label
        {
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ClipText = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _title.AddThemeColorOverride("font_color", TitleColor);
        _title.AddThemeFontSizeOverride("font_size", TitleFontSize);
        _content.AddChild(_title);

        _step = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MaxLinesVisible = StepMaxLines,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ClipText = true,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _step.AddThemeFontSizeOverride("font_size", LineFontSize);
        _content.AddChild(_step);

        Visible = false;
    }

    /// <summary>Refaz o painel com a missão atual do estado.</summary>
    public void Refresh(ClientQuestState state, GameData? data)
    {
        var current = state.Current;
        HasQuests = current is not null;
        _questId = current?.QuestId;
        if (current is null)
        {
            _title.Text = string.Empty;
            _step.Text = string.Empty;
            return;
        }

        _title.Text = QuestTexts.QuestName(current.QuestId, data);
        _step.Text = data is not null && data.TryGetQuest(current.QuestId, out var quest)
            ? QuestTexts.NextStep(quest, current.Progress, data)
            : string.Empty;
    }
}
