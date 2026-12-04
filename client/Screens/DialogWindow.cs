using System;
using Godot;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Dialogs;
using Valdren.Shared.Messages;

namespace Valdren.Client.Screens;

/// <summary>
/// Janela de diálogo com NPC: o nome do NPC, a fala e um botão numerado por
/// escolha visível ("1. texto", "2. texto"...), à direita do chat (x 396..784
/// em 960×540), acima da barra de ação e da fileira de buffs, com um rodapé que lembra as teclas
/// (<see cref="DialogKeyTexts.WindowHint"/>). Com a janela visível, a tecla F
/// escolhe a primeira opção (<see cref="TryChooseFirst"/>) e as teclas 1 a 9
/// escolhem pelo número (<see cref="TryChooseByNumber"/>), pela cena
/// principal; Esc a esconde. Não conhece a rede: o clique numa escolha avisa
/// a cena principal pelo <see cref="ChoiceSelected"/> com o índice da lista do
/// <see cref="DialogShown"/>, e a janela só muda com <see cref="ShowDialog"/>
/// e <see cref="Close"/>. Ver <c>docs/tecnico/interface-de-missoes.md</c>;
/// valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>,
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-missoes.md</c>
/// e <c>docs/design/2026-12-04-valores-provisorios-dialogo-pelo-teclado.md</c>.
/// </summary>
public partial class DialogWindow : PanelContainer
{
    /// <summary>
    /// Distância da borda de baixo, em pixels: a base da janela fica acima da
    /// fileira de buffs da barra de ação (y 410 em 960×540; ver
    /// <see cref="ActionBarLayout.DialogBottom"/>). PROVISÓRIO.
    /// </summary>
    public static int BottomOffset =>
        ActionBarHud.BaseHeight - ActionBarLayout.For(ActionBarHud.BaseWidth, ActionBarHud.BaseHeight).DialogBottom;

    /// <summary>Maior número de escolha que uma tecla alcança (teclas 1 a 9). PROVISÓRIO.</summary>
    public const int MaxNumberedChoice = 9;

    private Label _nameLabel = null!;
    private Label _textLabel = null!;
    private VBoxContainer _choices = null!;
    private int _choiceCount;

    /// <summary>Clique (ou tecla) numa escolha: o índice na lista do último <see cref="DialogShown"/>.</summary>
    public event Action<int>? ChoiceSelected;

    /// <summary>Id da entidade do NPC do diálogo aberto; <c>null</c> com a janela fechada.</summary>
    public int? NpcEntityId { get; private set; }

    /// <summary>Quantas escolhas a janela mostra; 0 com a janela fechada.</summary>
    public int ChoiceCount => Visible ? _choiceCount : 0;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _nameLabel = GetNode<Label>("Content/NameLabel");
        _textLabel = GetNode<Label>("Content/TextLabel");
        _choices = GetNode<VBoxContainer>("Content/Choices");

        // Rodapé com as teclas, criado aqui para não mexer na cena. PROVISÓRIO.
        var footer = new Label
        {
            Name = "KeysHint",
            Text = DialogKeyTexts.WindowHint,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            Modulate = new Color(1f, 1f, 1f, 0.7f),
        };
        GetNode<VBoxContainer>("Content").AddChild(footer);
        Visible = false;
    }

    /// <summary>Mostra o nó: nome do NPC, fala e um botão numerado por escolha, na ordem.</summary>
    public void ShowDialog(DialogShown shown)
    {
        ArgumentNullException.ThrowIfNull(shown);

        NpcEntityId = shown.NpcEntityId;
        _nameLabel.Text = shown.NpcName ?? string.Empty;
        _textLabel.Text = shown.Text ?? string.Empty;

        foreach (var child in _choices.GetChildren())
        {
            _choices.RemoveChild(child);
            child.QueueFree();
        }

        var texts = shown.Choices ?? [];
        _choiceCount = texts.Length;
        for (var i = 0; i < texts.Length; i++)
        {
            var index = i;
            var button = new Button
            {
                Name = $"Choice{i}",
                Text = $"{i + 1}. {texts[i] ?? string.Empty}",
                Alignment = HorizontalAlignment.Left,
            };
            button.Pressed += () => ChoiceSelected?.Invoke(index);
            _choices.AddChild(button);
        }

        Place();
        Visible = true;
    }

    /// <summary>
    /// Tecla numérica com a janela visível: escolhe a escolha de mesmo número
    /// (1 é a primeira), se existir.
    /// </summary>
    /// <returns><c>false</c> com a janela escondida ou sem escolha com esse número.</returns>
    public bool TryChooseByNumber(int number)
    {
        if (!Visible || number < 1 || number > MaxNumberedChoice || number > _choiceCount)
        {
            return false;
        }

        ChoiceSelected?.Invoke(number - 1);
        return true;
    }

    /// <summary>
    /// Tecla F com a janela visível: escolhe a primeira opção (índice 0), se
    /// existir, pelo mesmo caminho do clique.
    /// </summary>
    /// <returns><c>false</c> com a janela escondida ou sem escolha.</returns>
    public bool TryChooseFirst() => TryChooseByNumber(1);

    /// <summary>Esconde a janela (só no cliente; o servidor fecha o dele por conta própria).</summary>
    public void Close()
    {
        Visible = false;
        NpcEntityId = null;
    }

    /// <summary>
    /// À direita do chat, acima dos buffs: preso ao canto inferior esquerdo,
    /// em x <see cref="ActionBarLayout.DialogLeft"/> com
    /// <see cref="ActionBarLayout.DialogWidth"/> de largura, crescendo para
    /// cima. PROVISÓRIO (#240).
    /// </summary>
    private void Place()
    {
        ResetSize();
        SetAnchorsPreset(LayoutPreset.BottomLeft);
        GrowHorizontal = GrowDirection.End;
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = ActionBarLayout.DialogLeft;
        OffsetRight = ActionBarLayout.DialogLeft + ActionBarLayout.DialogWidth;
        OffsetBottom = -BottomOffset;
        OffsetTop = OffsetBottom;
    }
}
