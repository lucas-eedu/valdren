using System;
using System.Globalization;
using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Shops;

namespace Valdren.Client.Screens;

/// <summary>
/// Janela de uma loja de jogador (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>): título, dono e tipo,
/// e a lista com ícone, nome, quantidade restante e preço unitário. Para o
/// cliente, cada entrada tem a quantidade (<c>SpinBox</c>) e o botão
/// "Comprar" (ou "Vender", na loja de compra), que avisa
/// <see cref="DealRequested"/>. Para o dono, a mesma janela mostra o que
/// resta e o botão "Fechar loja" (<see cref="CloseShopRequested"/>). Não
/// muda nada por conta própria: só mostra o <see cref="ShopContents"/> que a
/// cena principal passa em <see cref="Refresh"/>. Criada em código, sem cena;
/// 480×340 no centro. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-lojas.md</c>.
/// </summary>
public partial class ShopWindow : PanelContainer
{
    /// <summary>Tamanho da janela, em pixels. PROVISÓRIO.</summary>
    public static readonly Vector2 WindowSize = new(480, 340);

    /// <summary>Lado do ícone de cada entrada, em pixels (o tile de 32). PROVISÓRIO.</summary>
    public const int IconSize = 32;

    private Label _title = null!;
    private Label _owner = null!;
    private VBoxContainer _rows = null!;
    private Button _closeShop = null!;

    /// <summary>Botão de negócio de uma entrada (índice, quantidade escolhida).</summary>
    public event Action<int, int>? DealRequested;

    /// <summary>Botão "Fechar loja" (só o dono vê).</summary>
    public event Action? CloseShopRequested;

    /// <summary>Botão de fechar a janela (a loja continua aberta).</summary>
    public event Action? CloseRequested;

    /// <summary>Id da entidade do dono da loja mostrada; 0 sem loja.</summary>
    public int OwnerEntityId { get; private set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = WindowSize;

        var content = new VBoxContainer { Name = "Content" };
        AddChild(content);

        var header = new HBoxContainer { Name = "Header" };
        content.AddChild(header);
        _title = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        header.AddChild(_title);
        var close = new Button { Text = "X" };
        close.Pressed += () => CloseRequested?.Invoke();
        header.AddChild(close);

        _owner = new Label();
        content.AddChild(_owner);

        var scroll = new ScrollContainer
        {
            Name = "Scroll",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 220),
        };
        content.AddChild(scroll);
        _rows = new VBoxContainer { Name = "Rows", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_rows);

        var buttons = new HBoxContainer { Name = "Buttons", Alignment = BoxContainer.AlignmentMode.End };
        content.AddChild(buttons);
        _closeShop = new Button { Text = ShopTexts.CloseShop };
        _closeShop.Pressed += () => CloseShopRequested?.Invoke();
        buttons.AddChild(_closeShop);

        SetAnchorsPreset(LayoutPreset.Center);
        OffsetLeft = -WindowSize.X / 2f;
        OffsetRight = WindowSize.X / 2f;
        OffsetTop = -WindowSize.Y / 2f;
        OffsetBottom = WindowSize.Y / 2f;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Both;
        Visible = false;
    }

    /// <summary>Mostra a loja.</summary>
    /// <param name="contents">Conteúdo mandado pelo servidor.</param>
    /// <param name="isOwner">Se quem vê é o dono (sem negócio, com "Fechar loja").</param>
    /// <param name="data">Dados do jogo, para o nome e o ícone dos itens; sem eles, o id.</param>
    public void Refresh(ShopContents contents, bool isOwner, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(contents);

        OwnerEntityId = contents.OwnerEntityId;
        _title.Text = contents.Title;
        _owner.Text = ShopTexts.KindName(contents.Kind) + " — " + contents.OwnerName;
        _closeShop.Visible = isOwner;

        foreach (var child in _rows.GetChildren())
        {
            child.QueueFree();
        }

        var listings = contents.Listings ?? [];
        for (var i = 0; i < listings.Length; i++)
        {
            var index = i;
            var entry = listings[i];
            ItemData? item = null;
            data?.TryGetItem(entry.ItemId, out item);

            var row = new HBoxContainer();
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
                Text = item?.Name ?? entry.ItemId,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
                ClipText = true,
            });
            row.AddChild(new Label
            {
                Text = ShopTexts.Remaining(entry.Quantity),
                VerticalAlignment = VerticalAlignment.Center,
                CustomMinimumSize = new Vector2(80, 0),
            });
            row.AddChild(new Label
            {
                Text = ShopTexts.Price + ": " + entry.UnitPrice.ToString(CultureInfo.InvariantCulture),
                VerticalAlignment = VerticalAlignment.Center,
                CustomMinimumSize = new Vector2(100, 0),
            });

            if (!isOwner && entry.Quantity > 0)
            {
                var quantity = new SpinBox
                {
                    MinValue = 1,
                    MaxValue = entry.Quantity,
                    Step = 1,
                    Value = 1,
                    TooltipText = ShopTexts.Quantity,
                    CustomMinimumSize = new Vector2(80, 0),
                };
                row.AddChild(quantity);
                var deal = new Button { Text = ShopTexts.DealButton(contents.Kind) };
                deal.Pressed += () => DealRequested?.Invoke(index, (int)quantity.Value);
                row.AddChild(deal);
            }

            _rows.AddChild(row);
        }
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
        OwnerEntityId = 0;
    }
}
