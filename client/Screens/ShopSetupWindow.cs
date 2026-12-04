using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Shops;

namespace Valdren.Client.Screens;

/// <summary>
/// Montagem da própria loja de jogador (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>): o tipo (venda ou
/// compra), o título e a lista das entradas, cada uma com ícone, nome,
/// quantidade e preço editáveis e o botão de tirar, mais o botão "Abrir
/// loja". Aceita soltar um item arrastado do inventário
/// (<see cref="ItemDropped"/>), também na loja de compra (o jogador escolhe o
/// que quer comprar a partir de um item que já tem). Não guarda estado: avisa
/// cada mudança e mostra o <see cref="ClientShopState"/> que a cena principal
/// passa em <see cref="Refresh"/>. Criada em código, sem cena; 480×340 no
/// centro. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-lojas.md</c>.
/// </summary>
public partial class ShopSetupWindow : PanelContainer
{
    /// <summary>Tamanho da janela, em pixels. PROVISÓRIO.</summary>
    public static readonly Vector2 WindowSize = new(480, 340);

    /// <summary>Lado do ícone de cada entrada, em pixels (o tile de 32). PROVISÓRIO.</summary>
    public const int IconSize = 32;

    private OptionButton _kind = null!;
    private LineEdit _title = null!;
    private VBoxContainer _rows = null!;
    private Button _openButton = null!;

    /// <summary>Um item arrastado (do espaço indicado) foi solto na lista.</summary>
    public event Action<ItemSlotRef>? ItemDropped;

    /// <summary>O tipo da loja mudou.</summary>
    public event Action<PlayerShopKind>? KindChanged;

    /// <summary>O título digitado mudou.</summary>
    public event Action<string>? TitleChanged;

    /// <summary>A quantidade de uma entrada mudou (índice, quantidade).</summary>
    public event Action<int, int>? QuantityChanged;

    /// <summary>O preço de uma entrada mudou (índice, preço unitário).</summary>
    public event Action<int, int>? PriceChanged;

    /// <summary>Botão de tirar uma entrada (índice).</summary>
    public event Action<int>? RemoveRequested;

    /// <summary>Botão "Abrir loja".</summary>
    public event Action? OpenRequested;

    /// <summary>Botão de fechar a janela (a montagem fica guardada).</summary>
    public event Action? CloseRequested;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = WindowSize;

        var content = new VBoxContainer { Name = "Content" };
        AddChild(content);

        var header = new HBoxContainer { Name = "Header" };
        content.AddChild(header);
        _kind = new OptionButton { Name = "Kind" };
        _kind.AddItem(ShopTexts.SellShop, (int)PlayerShopKind.Sell);
        _kind.AddItem(ShopTexts.BuyShop, (int)PlayerShopKind.Buy);
        _kind.ItemSelected += index => KindChanged?.Invoke((PlayerShopKind)_kind.GetItemId((int)index));
        header.AddChild(_kind);
        _title = new LineEdit
        {
            Name = "Title",
            PlaceholderText = ShopTexts.TitleLabel,
            MaxLength = ShopRules.MaxTitleLength,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _title.TextChanged += text => TitleChanged?.Invoke(text);
        header.AddChild(_title);
        var close = new Button { Text = "X" };
        close.Pressed += () => CloseRequested?.Invoke();
        header.AddChild(close);

        var labels = new HBoxContainer { Name = "Labels" };
        content.AddChild(labels);
        labels.AddChild(new Control { CustomMinimumSize = new Vector2(IconSize, 0) });
        labels.AddChild(new Label { Text = string.Empty, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        labels.AddChild(new Label { Text = ShopTexts.Quantity, CustomMinimumSize = new Vector2(110, 0) });
        labels.AddChild(new Label { Text = ShopTexts.Price, CustomMinimumSize = new Vector2(130, 0) });

        var scroll = new ScrollContainer
        {
            Name = "Scroll",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 200),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AcceptInventoryDrops(scroll);
        content.AddChild(scroll);
        _rows = new VBoxContainer
        {
            Name = "Rows",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Stop,
        };
        AcceptInventoryDrops(_rows);
        scroll.AddChild(_rows);

        content.AddChild(new Label
        {
            Text = ShopTexts.DropHint,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(WindowSize.X - 16, 0),
        });

        var buttons = new HBoxContainer { Name = "Buttons", Alignment = BoxContainer.AlignmentMode.End };
        content.AddChild(buttons);
        _openButton = new Button { Text = ShopTexts.OpenShop };
        _openButton.Pressed += () => OpenRequested?.Invoke();
        buttons.AddChild(_openButton);

        SetAnchorsPreset(LayoutPreset.Center);
        OffsetLeft = -WindowSize.X / 2f;
        OffsetRight = WindowSize.X / 2f;
        OffsetTop = -WindowSize.Y / 2f;
        OffsetBottom = WindowSize.Y / 2f;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Both;
        Visible = false;
    }

    /// <summary>
    /// Mostra a montagem: o tipo, o título e as entradas. Chamada ao abrir a
    /// janela e quando a lista muda de tamanho (item acrescentado ou tirado),
    /// não a cada número digitado, para não tirar o foco do campo.
    /// </summary>
    /// <param name="state">Espelho da loja no cliente.</param>
    /// <param name="data">Dados do jogo, para o nome e o ícone dos itens; sem eles, o id.</param>
    public void Refresh(ClientShopState state, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(state);

        _kind.Select(_kind.GetItemIndex((int)state.SetupKind));
        if (_title.Text != state.SetupTitle)
        {
            _title.Text = state.SetupTitle;
        }

        FillRows(state.SetupListings, data);
        _openButton.Disabled = state.SetupListings.Count == 0;
    }

    /// <summary>Abre a janela.</summary>
    public void Open()
    {
        Visible = true;
    }

    /// <summary>Fecha a janela.</summary>
    public void Close()
    {
        Visible = false;
    }

    private void FillRows(IReadOnlyList<ShopListing> listings, GameData? data)
    {
        foreach (var child in _rows.GetChildren())
        {
            child.QueueFree();
        }

        for (var i = 0; i < listings.Count; i++)
        {
            var index = i;
            var entry = listings[i];
            ItemData? item = null;
            data?.TryGetItem(entry.ItemId, out item);

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Stop };
            AcceptInventoryDrops(row);
            row.AddChild(new TextureRect
            {
                MouseFilter = MouseFilterEnum.Ignore,
                Texture = ItemIconTextures.Get(item is null ? ItemIcons.QuestKey : ItemIcons.KeyFor(item)),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                TextureFilter = TextureFilterEnum.Nearest,
                CustomMinimumSize = new Vector2(IconSize, IconSize),
            });
            row.AddChild(new Label
            {
                MouseFilter = MouseFilterEnum.Ignore,
                Text = item?.Name ?? entry.ItemId,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
            });

            var quantity = new SpinBox
            {
                MinValue = 1,
                MaxValue = item?.MaxStack is { } max ? Math.Max(1, max) * (double)Inventory.SlotCount : 1_000_000,
                Step = 1,
                Value = entry.Quantity,
                CustomMinimumSize = new Vector2(110, 0),
            };
            quantity.ValueChanged += value => QuantityChanged?.Invoke(index, (int)value);
            row.AddChild(quantity);

            var price = new SpinBox
            {
                MinValue = ShopRules.MinUnitPrice,
                MaxValue = ShopRules.MaxUnitPrice,
                Step = 1,
                Value = entry.UnitPrice,
                CustomMinimumSize = new Vector2(130, 0),
            };
            price.ValueChanged += value => PriceChanged?.Invoke(index, (int)value);
            row.AddChild(price);

            var remove = new Button { Text = "X" };
            remove.Pressed += () => RemoveRequested?.Invoke(index);
            row.AddChild(remove);

            _rows.AddChild(row);
        }
    }

    /// <summary>
    /// Faz o controle aceitar soltar um item arrastado de um
    /// <see cref="ItemSlotControl"/> do inventário (o arrastar nativo, pelo
    /// <see cref="Control.SetDragForwarding"/>), avisando <see cref="ItemDropped"/>.
    /// </summary>
    private void AcceptInventoryDrops(Control control)
    {
        control.SetDragForwarding(
            Callable.From<Vector2, Variant>(_ => default),
            Callable.From<Vector2, Variant, bool>((_, data) =>
                ItemSlotControl.TryReadDrag(data, out var from) && from.Area == ItemArea.Inventory),
            Callable.From<Vector2, Variant>((_, data) =>
            {
                if (ItemSlotControl.TryReadDrag(data, out var from) && from.Area == ItemArea.Inventory)
                {
                    ItemDropped?.Invoke(from);
                }
            }));
    }
}
