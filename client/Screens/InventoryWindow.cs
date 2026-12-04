using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Client.Screens;

/// <summary>
/// Janela de inventário (tecla I): título, a grade de 6 colunas com um
/// <see cref="ItemSlotControl"/> por espaço (a quantidade vem do
/// <c>SlotCount</c> do <c>InventoryState</c>), uma linha de aviso para as
/// recusas e o botão de fechar. Soltar um item no fundo da janela conta como
/// soltar no inventário (para desequipar). Não conhece a rede: avisa a cena
/// principal pelos eventos e só muda com <see cref="Refresh"/>.
/// </summary>
public partial class InventoryWindow : PanelContainer
{
    /// <summary>Distância até a borda da tela, em pixels. PROVISÓRIO.</summary>
    public const int ScreenMargin = 16;

    /// <summary>Tempo do aviso de recusa, em segundos. PROVISÓRIO: igual ao aviso de subida de nível.</summary>
    public const double NoticeSeconds = 3.0;

    private readonly List<ItemSlotControl> _slots = new();

    private GridContainer _grid = null!;
    private Label _noticeLabel = null!;
    private ulong _noticeHideAtMs;

    /// <summary>Clique duplo num espaço.</summary>
    public event Action<ItemSlotRef>? SlotDoubleClicked;

    /// <summary>Algo arrastado (primeiro argumento) foi solto num espaço ou no fundo (segundo).</summary>
    public event Action<ItemSlotRef, ItemSlotRef>? ItemDropped;

    /// <summary>Botão de fechar.</summary>
    public event Action? CloseRequested;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        GetNode<Label>("Content/Header/TitleLabel").Text = PlayerMessages.InventoryTitle;
        GetNode<Button>("Content/Header/CloseButton").Pressed += () => CloseRequested?.Invoke();
        _grid = GetNode<GridContainer>("Content/Grid");
        _noticeLabel = GetNode<Label>("Content/NoticeLabel");

        BuildSlots(Inventory.SlotCount);
        Place();
        Visible = false;
    }

    public override void _Process(double delta)
    {
        if (_noticeLabel.Text.Length > 0 && Time.GetTicksMsec() >= _noticeHideAtMs)
        {
            _noticeLabel.Text = string.Empty;
        }
    }

    /// <summary>Mostra os espaços do estado espelhado.</summary>
    public void Refresh(ClientItemState state, string classId, int level, GameData? data)
    {
        if (_slots.Count != state.SlotCount)
        {
            BuildSlots(state.SlotCount);
            Place();
        }

        for (var i = 0; i < _slots.Count; i++)
        {
            var content = state.SlotAt(i);
            _slots[i].ShowContent(content.ItemId, content.Quantity, classId, level, data);
        }
    }

    /// <summary>Mostra o aviso por <see cref="NoticeSeconds"/>.</summary>
    public void ShowNotice(string text)
    {
        _noticeLabel.Text = text;
        _noticeHideAtMs = Time.GetTicksMsec() + (ulong)(NoticeSeconds * 1000);
    }

    /// <summary>Esconde a janela e apaga o aviso.</summary>
    public void Close()
    {
        Visible = false;
        _noticeLabel.Text = string.Empty;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => ItemSlotControl.TryReadDrag(data, out _);

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (ItemSlotControl.TryReadDrag(data, out var from))
        {
            ItemDropped?.Invoke(from, ItemSlotRef.InventoryBackground);
        }
    }

    private void BuildSlots(int count)
    {
        foreach (var slot in _slots)
        {
            slot.QueueFree();
        }

        _slots.Clear();
        for (var i = 0; i < count; i++)
        {
            var slot = new ItemSlotControl { Name = $"Slot{i}", SlotRef = ItemSlotRef.InInventory(i) };
            slot.DoubleClicked += at => SlotDoubleClicked?.Invoke(at);
            slot.Dropped += (from, to) => ItemDropped?.Invoke(from, to);
            _grid.AddChild(slot);
            _slots.Add(slot);
        }
    }

    /// <summary>Encosta a janela à direita da tela, centrada na vertical. PROVISÓRIO.</summary>
    private void Place()
    {
        ResetSize();
        SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight, LayoutPresetMode.Minsize, ScreenMargin);
        GrowHorizontal = GrowDirection.Begin;
        GrowVertical = GrowDirection.Both;
    }
}
