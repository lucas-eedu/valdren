using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;

namespace Valdren.Client.Screens;

/// <summary>
/// Janela de equipamento (tecla C), em duas colunas para caber em 960×540:
/// à esquerda os 8 espaços na ordem de <see cref="EquipmentSlot"/>, cada um
/// com o nome (<see cref="ItemTexts"/>; a mão secundária marcada
/// "(bloqueada)" com arma de duas mãos na principal); à direita o painel de
/// atributos do último <see cref="PlayerStatus"/> (<see cref="StatsPanelText"/>);
/// embaixo, na largura toda, uma linha de aviso para as recusas; e o botão
/// de fechar. Não conhece a rede: avisa a cena principal pelos eventos
/// e só muda com <see cref="Refresh"/>.
/// </summary>
public partial class EquipmentWindow : PanelContainer
{
    private readonly List<ItemSlotControl> _slots = new();
    private readonly List<Label> _slotNames = new();

    private Label _statsLabel = null!;
    private Label _noticeLabel = null!;
    private ulong _noticeHideAtMs;

    /// <summary>Clique duplo num espaço.</summary>
    public event Action<ItemSlotRef>? SlotDoubleClicked;

    /// <summary>Algo arrastado (primeiro argumento) foi solto num espaço (segundo).</summary>
    public event Action<ItemSlotRef, ItemSlotRef>? ItemDropped;

    /// <summary>Botão de fechar.</summary>
    public event Action? CloseRequested;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        GetNode<Label>("Content/Header/TitleLabel").Text = PlayerMessages.EquipmentTitle;
        GetNode<Label>("Content/Body/Attributes/AttributesTitle").Text = PlayerMessages.AttributesTitle;
        GetNode<Button>("Content/Header/CloseButton").Pressed += () => CloseRequested?.Invoke();
        _statsLabel = GetNode<Label>("Content/Body/Attributes/StatsLabel");
        _noticeLabel = GetNode<Label>("Content/NoticeLabel");

        var grid = GetNode<GridContainer>("Content/Body/Slots");
        foreach (var slot in Enum.GetValues<EquipmentSlot>())
        {
            var name = new Label
            {
                Name = $"{slot}Name",
                Text = ItemTexts.SlotName(slot),
                VerticalAlignment = VerticalAlignment.Center,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            grid.AddChild(name);
            _slotNames.Add(name);

            var control = new ItemSlotControl { Name = $"{slot}Slot", SlotRef = ItemSlotRef.InEquipment(slot) };
            control.DoubleClicked += at => SlotDoubleClicked?.Invoke(at);
            control.Dropped += (from, to) => ItemDropped?.Invoke(from, to);
            grid.AddChild(control);
            _slots.Add(control);
        }

        ResetSize();
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterLeft, LayoutPresetMode.Minsize, InventoryWindow.ScreenMargin);
        GrowHorizontal = GrowDirection.End;
        GrowVertical = GrowDirection.Both;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        if (_noticeLabel.Text.Length > 0 && Time.GetTicksMsec() >= _noticeHideAtMs)
        {
            _noticeLabel.Text = string.Empty;
        }
    }

    /// <summary>Mostra o equipamento espelhado e os atributos do último estado (sem estado, o painel fica vazio).</summary>
    public void Refresh(ClientItemState state, string classId, int level, PlayerStatus? status, GameData? data)
    {
        foreach (var slot in Enum.GetValues<EquipmentSlot>())
        {
            var index = (int)slot;
            _slots[index].ShowContent(state.EquippedAt(slot), 1, classId, level, data);
            _slotNames[index].Text = ItemTexts.SlotName(slot);
        }

        if (state.IsOffHandBlocked(data))
        {
            var offHand = (int)EquipmentSlot.OffHand;
            _slotNames[offHand].Text = $"{ItemTexts.SlotName(EquipmentSlot.OffHand)} {ItemTexts.OffHandBlocked}";
        }

        _statsLabel.Text = status is null
            ? string.Empty
            : string.Join("\n", StatsPanelText.Lines(status, state.EquippedIds, data));
    }

    /// <summary>Mostra o aviso por <see cref="InventoryWindow.NoticeSeconds"/>.</summary>
    public void ShowNotice(string text)
    {
        _noticeLabel.Text = text;
        _noticeHideAtMs = Time.GetTicksMsec() + (ulong)(InventoryWindow.NoticeSeconds * 1000);
    }

    /// <summary>Esconde a janela e apaga o aviso.</summary>
    public void Close()
    {
        Visible = false;
        _noticeLabel.Text = string.Empty;
    }
}
