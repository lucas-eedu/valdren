using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Trade;

namespace Valdren.Client.Screens;

/// <summary>
/// Janela da troca direta (ver
/// <c>docs/tecnico/2026-12-04-troca-entre-jogadores.md</c>): duas colunas,
/// "Sua oferta" e a oferta do parceiro, cada entrada com ícone, nome e
/// quantidade, a marca de confirmado de cada lado e os botões "Confirmar" e
/// "Cancelar". Aceita soltar um item arrastado do inventário na própria
/// oferta (<see cref="ItemDropped"/>) e o clique numa entrada da própria
/// oferta pede para tirá-la (<see cref="EntryClicked"/>). Não muda nada por
/// conta própria: só mostra o <see cref="ClientTradeState"/> que a cena
/// principal passa em <see cref="Refresh"/>. Criada em código, sem cena;
/// 460×320 no centro. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-troca.md</c>.
/// </summary>
public partial class TradeWindow : PanelContainer
{
    /// <summary>Tamanho da janela, em pixels. PROVISÓRIO.</summary>
    public static readonly Vector2 WindowSize = new(460, 320);

    /// <summary>Lado do ícone de cada entrada, em pixels (o tile de 32). PROVISÓRIO.</summary>
    public const int IconSize = 32;

    /// <summary>Cor da marca de confirmado. PROVISÓRIO.</summary>
    public static readonly Color ConfirmedColor = Color.FromHtml("#60d060");

    private Label _myTitle = null!;
    private Label _partnerTitle = null!;
    private Label _myConfirmed = null!;
    private Label _partnerConfirmed = null!;
    // Metadado de cada linha das ofertas com o id do item.
    private const string ItemIdMeta = "item_id";

    private VBoxContainer _myOffer = null!;
    private VBoxContainer _partnerOffer = null!;
    private Button _confirmButton = null!;

    /// <summary>Um item arrastado (do espaço indicado) foi solto na própria oferta.</summary>
    public event Action<ItemSlotRef>? ItemDropped;

    /// <summary>Clique numa entrada da própria oferta (o id do item).</summary>
    public event Action<string>? EntryClicked;

    /// <summary>Botão "Confirmar".</summary>
    public event Action? ConfirmRequested;

    /// <summary>Botão "Cancelar".</summary>
    public event Action? CancelRequested;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = WindowSize;

        var content = new VBoxContainer { Name = "Content" };
        AddChild(content);

        var columns = new HBoxContainer { Name = "Columns", SizeFlagsVertical = SizeFlags.ExpandFill };
        content.AddChild(columns);

        var mine = new VBoxContainer { Name = "Mine", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(mine);
        _myTitle = new Label { Text = TradeTexts.MyOfferTitle };
        mine.AddChild(_myTitle);
        _myOffer = new VBoxContainer
        {
            Name = "MyOffer",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 180),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AcceptInventoryDrops(_myOffer);
        mine.AddChild(_myOffer);
        _myConfirmed = new Label();
        _myConfirmed.AddThemeColorOverride("font_color", ConfirmedColor);
        mine.AddChild(_myConfirmed);

        columns.AddChild(new VSeparator());

        var theirs = new VBoxContainer { Name = "Theirs", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(theirs);
        _partnerTitle = new Label();
        theirs.AddChild(_partnerTitle);
        _partnerOffer = new VBoxContainer
        {
            Name = "PartnerOffer",
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 180),
        };
        theirs.AddChild(_partnerOffer);
        _partnerConfirmed = new Label();
        _partnerConfirmed.AddThemeColorOverride("font_color", ConfirmedColor);
        theirs.AddChild(_partnerConfirmed);

        content.AddChild(new Label
        {
            Text = TradeTexts.DropHint,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(WindowSize.X - 16, 0),
        });

        var buttons = new HBoxContainer { Name = "Buttons", Alignment = BoxContainer.AlignmentMode.End };
        content.AddChild(buttons);
        _confirmButton = new Button { Text = TradeTexts.Confirm };
        _confirmButton.Pressed += () => ConfirmRequested?.Invoke();
        buttons.AddChild(_confirmButton);
        var cancel = new Button { Text = TradeTexts.Cancel };
        cancel.Pressed += () => CancelRequested?.Invoke();
        buttons.AddChild(cancel);

        SetAnchorsPreset(LayoutPreset.Center);
        OffsetLeft = -WindowSize.X / 2f;
        OffsetRight = WindowSize.X / 2f;
        OffsetTop = -WindowSize.Y / 2f;
        OffsetBottom = WindowSize.Y / 2f;
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Both;
        Visible = false;
    }

    /// <summary>Mostra o estado da troca (as duas ofertas e as confirmações).</summary>
    /// <param name="state">Espelho da troca.</param>
    /// <param name="data">Dados do jogo, para o nome e o ícone dos itens; sem eles, o id.</param>
    public void Refresh(ClientTradeState state, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(state);

        _partnerTitle.Text = TradeTexts.PartnerOfferTitle(state.PartnerName);
        _myConfirmed.Text = state.MyConfirmed ? TradeTexts.ConfirmedMark : string.Empty;
        _partnerConfirmed.Text = state.PartnerConfirmed ? TradeTexts.ConfirmedMark : string.Empty;
        _confirmButton.Disabled = state.MyConfirmed;
        ShowMyOffer(state.MyOffer, data);
        FillRows(_partnerOffer, state.PartnerOffer, data);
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

    /// <summary>Refaz as linhas da oferta numa coluna; cada linha guarda o id do item no metadado <see cref="ItemIdMeta"/>.</summary>
    private static void FillRows(VBoxContainer column, IReadOnlyList<TradeOfferItem> offer, GameData? data)
    {
        foreach (var child in column.GetChildren())
        {
            child.QueueFree();
        }

        foreach (var entry in offer)
        {
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.SetMeta(ItemIdMeta, entry.ItemId);
            ItemData? item = null;
            data?.TryGetItem(entry.ItemId, out item);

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
            });
            row.AddChild(new Label
            {
                MouseFilter = MouseFilterEnum.Ignore,
                Text = "x" + entry.Quantity.ToString(CultureInfo.InvariantCulture),
                VerticalAlignment = VerticalAlignment.Center,
            });
            column.AddChild(row);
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

    /// <summary>Refaz as linhas da própria oferta: cada uma aceita soltar item e avisa o clique.</summary>
    private void ShowMyOffer(IReadOnlyList<TradeOfferItem> offer, GameData? data)
    {
        FillRows(_myOffer, offer, data);
        foreach (var child in _myOffer.GetChildren())
        {
            if (child is not Control row || row.IsQueuedForDeletion() || !row.HasMeta(ItemIdMeta))
            {
                continue;
            }

            var itemId = row.GetMeta(ItemIdMeta).AsString();
            row.MouseFilter = MouseFilterEnum.Stop;
            AcceptInventoryDrops(row);
            row.GuiInput += @event =>
            {
                if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    EntryClicked?.Invoke(itemId);
                    row.AcceptEvent();
                }
            };
        }
    }
}
