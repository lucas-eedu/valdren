using System;
using Godot;
using Valdren.Shared.Messages;

namespace Valdren.Client.Screens;

/// <summary>
/// Janela mínima de diálogo com NPC: o nome do NPC, a fala e um botão por
/// escolha visível, no centro inferior da tela, acima da barra de skills.
/// Mínima de propósito (tarefa 4.3): sem marcadores nem rastreador de
/// missões, que chegam com a tarefa 6.4. Não conhece a rede: o clique numa
/// escolha avisa a cena principal pelo <see cref="ChoiceSelected"/> com o
/// índice da lista do <see cref="DialogShown"/>, e a janela só muda com
/// <see cref="ShowDialog"/> e <see cref="Close"/>. Valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>.
/// </summary>
public partial class DialogWindow : PanelContainer
{
    /// <summary>
    /// Distância da borda de baixo, em pixels: a margem do HUD, a barra de
    /// skills e a linha dos avisos curtos (que fica entre as duas). PROVISÓRIO.
    /// </summary>
    public const int BottomOffset = CombatHud.Margin + SkillBar.SlotPixels + 40;

    private Label _nameLabel = null!;
    private Label _textLabel = null!;
    private VBoxContainer _choices = null!;

    /// <summary>Clique numa escolha: o índice na lista do último <see cref="DialogShown"/>.</summary>
    public event Action<int>? ChoiceSelected;

    /// <summary>Id da entidade do NPC do diálogo aberto; <c>null</c> com a janela fechada.</summary>
    public int? NpcEntityId { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        _nameLabel = GetNode<Label>("Content/NameLabel");
        _textLabel = GetNode<Label>("Content/TextLabel");
        _choices = GetNode<VBoxContainer>("Content/Choices");
        Visible = false;
    }

    /// <summary>Mostra o nó: nome do NPC, fala e um botão por escolha, na ordem.</summary>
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
        for (var i = 0; i < texts.Length; i++)
        {
            var index = i;
            var button = new Button
            {
                Name = $"Choice{i}",
                Text = texts[i] ?? string.Empty,
                Alignment = HorizontalAlignment.Left,
            };
            button.Pressed += () => ChoiceSelected?.Invoke(index);
            _choices.AddChild(button);
        }

        Place();
        Visible = true;
    }

    /// <summary>Esconde a janela (só no cliente; o servidor fecha o dele por conta própria).</summary>
    public void Close()
    {
        Visible = false;
        NpcEntityId = null;
    }

    /// <summary>Centro inferior da tela, acima da barra de skills. PROVISÓRIO.</summary>
    private void Place()
    {
        ResetSize();
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize, BottomOffset);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Begin;
    }
}
