using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Quests;

namespace Valdren.Client.Screens;

/// <summary>
/// Rastreador de missões, no lado direito da tela, logo abaixo do minimapa
/// (no topo quando ele está escondido): cada missão ativa com o nome e uma
/// linha por objetivo, ou a linha "pronta para entregar" quando todos estão
/// cumpridos. Sem missão ativa, fica escondido. Só desenha o
/// <see cref="ClientQuestState"/> com os <see cref="QuestTexts"/>; não pega o
/// clique do mundo. Ver <c>docs/tecnico/interface-de-missoes.md</c>.
/// </summary>
public partial class QuestTracker : PanelContainer
{
    /// <summary>Largura do rastreador, em pixels. PROVISÓRIO.</summary>
    public const int Width = 220;

    /// <summary>Distância até a borda direita da tela e até o minimapa, em pixels. PROVISÓRIO.</summary>
    public const int Margin = 8;

    /// <summary>Cor do nome da missão. PROVISÓRIO: amarelo dos marcadores.</summary>
    public static readonly Color TitleColor = Color.FromHtml("#f0d040");

    /// <summary>Tamanho da fonte das linhas de objetivo. PROVISÓRIO.</summary>
    public const int LineFontSize = 13;

    private VBoxContainer _content = null!;

    /// <summary>Se há alguma missão para mostrar (o último <see cref="Refresh"/> teve missão ativa).</summary>
    public bool HasQuests { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _content = GetNode<VBoxContainer>("Content");
        _content.MouseFilter = MouseFilterEnum.Ignore;
        PlaceAt(Margin);
        Visible = false;
    }

    /// <summary>Refaz as linhas com o estado atual.</summary>
    public void Refresh(ClientQuestState state, GameData? data)
    {
        foreach (var child in _content.GetChildren())
        {
            _content.RemoveChild(child);
            child.QueueFree();
        }

        HasQuests = state.Count > 0;
        foreach (var entry in state.Active)
        {
            var title = AddLine(QuestTexts.QuestName(entry.QuestId, data), 0);
            title.AddThemeColorOverride("font_color", TitleColor);

            if (data is null || !data.TryGetQuest(entry.QuestId, out var quest))
            {
                continue;
            }

            if (ClientQuestState.AllObjectivesDone(quest, entry.Progress))
            {
                AddLine(QuestTexts.ReadyToDeliver(quest, data), LineFontSize);
                continue;
            }

            foreach (var line in QuestTexts.Objectives(quest, entry.Progress, data))
            {
                AddLine(line, LineFontSize);
            }
        }

        ResetSize();
    }

    /// <summary>Encosta o rastreador à direita, com o topo na altura dada, em pixels.</summary>
    public void PlaceAt(float top)
    {
        SetAnchorsPreset(LayoutPreset.TopRight);
        GrowHorizontal = GrowDirection.Begin;
        GrowVertical = GrowDirection.End;
        OffsetLeft = -(Width + Margin);
        OffsetRight = -Margin;
        OffsetTop = top;
        OffsetBottom = top;
        ResetSize();
    }

    private Label AddLine(string text, int fontSize)
    {
        var label = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(Width - 16, 0),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        if (fontSize > 0)
        {
            label.AddThemeFontSizeOverride("font_size", fontSize);
        }

        _content.AddChild(label);
        return label;
    }
}
