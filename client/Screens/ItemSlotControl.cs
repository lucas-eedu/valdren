using System;
using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Client.Screens;

/// <summary>
/// Um espaço das telas de itens (inventário ou equipamento): fundo, ícone e
/// quantidade, com a dica nativa do Godot (<see cref="Control.TooltipText"/>),
/// clique duplo e arrastar e soltar nativos. Não muda nada por conta própria:
/// avisa a janela por <see cref="DoubleClicked"/> e <see cref="Dropped"/>, e
/// só troca o que mostra quando a janela chama <see cref="ShowContent"/> com
/// o estado vindo do servidor. Valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-telas-de-itens.md</c>.
/// </summary>
public partial class ItemSlotControl : Panel
{
    /// <summary>Lado do espaço, em pixels. PROVISÓRIO.</summary>
    public const int SlotSize = 40;

    /// <summary>Lado do ícone, em pixels (o tile de 32). PROVISÓRIO.</summary>
    public const int IconSize = 32;

    /// <summary>Cor do fundo do espaço. PROVISÓRIO.</summary>
    public static readonly Color BackgroundColor = Color.FromHtml("#303030");

    /// <summary>Cor do fundo do espaço com item que o personagem não pode usar. PROVISÓRIO.</summary>
    public static readonly Color UnusableColor = Color.FromHtml("#802020");

    /// <summary>Modulação do ícone de item que o personagem não pode usar. PROVISÓRIO.</summary>
    public static readonly Color UnusableModulate = Color.FromHtml("#ff8080");

    /// <summary>Cor da borda do espaço. PROVISÓRIO.</summary>
    public static readonly Color BorderColor = Color.FromHtml("#606060");

    // Chaves do dicionário de arrastar.
    private const string AreaKey = "area";
    private const string IndexKey = "index";
    private const string ItemIdKey = "itemId";

    private readonly StyleBoxFlat _style = new()
    {
        BgColor = BackgroundColor,
        BorderColor = BorderColor,
        BorderWidthLeft = 1,
        BorderWidthTop = 1,
        BorderWidthRight = 1,
        BorderWidthBottom = 1,
    };

    private TextureRect _icon = null!;
    private Label _quantity = null!;
    private bool _hasItem;
    private string _itemId = string.Empty;

    /// <summary>Onde este espaço fica (área e índice).</summary>
    public ItemSlotRef SlotRef { get; set; }

    /// <summary>Clique duplo com o botão esquerdo neste espaço.</summary>
    public event Action<ItemSlotRef>? DoubleClicked;

    /// <summary>Algo arrastado de outro espaço (primeiro argumento) foi solto aqui (segundo).</summary>
    public event Action<ItemSlotRef, ItemSlotRef>? Dropped;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(SlotSize, SlotSize);
        MouseFilter = MouseFilterEnum.Stop;
        AddThemeStyleboxOverride("panel", _style);

        var offset = (SlotSize - IconSize) / 2f;
        _icon = new TextureRect
        {
            Name = "Icon",
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.Nearest,
            Position = new Vector2(offset, offset),
            Size = new Vector2(IconSize, IconSize),
        };
        AddChild(_icon);

        _quantity = new Label
        {
            Name = "Quantity",
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        _quantity.SetAnchorsPreset(LayoutPreset.FullRect);
        _quantity.AddThemeColorOverride("font_outline_color", Colors.Black);
        _quantity.AddThemeConstantOverride("outline_size", 4);
        AddChild(_quantity);

        ShowEmpty();
    }

    /// <summary>Mostra o espaço vazio: só o fundo, sem dica.</summary>
    public void ShowEmpty()
    {
        _hasItem = false;
        _itemId = string.Empty;
        _icon.Texture = null;
        _icon.Modulate = Colors.White;
        _quantity.Text = string.Empty;
        _style.BgColor = BackgroundColor;
        TooltipText = string.Empty;
    }

    /// <summary>
    /// Mostra o item: ícone pela chave de <see cref="ItemIcons"/>, quantidade
    /// em pilhas acima de 1, dica de <see cref="ItemTooltip"/> e o destaque em
    /// vermelho quando o personagem não pode usá-lo.
    /// </summary>
    /// <param name="itemId">Id do item; vazio ou <c>null</c> mostra o espaço vazio.</param>
    /// <param name="quantity">Quantidade.</param>
    /// <param name="classId">Classe do personagem (vazia quando não é conhecida).</param>
    /// <param name="level">Nível do personagem.</param>
    /// <param name="data">Dados do jogo; sem eles, ou com id desconhecido, o espaço mostra o ícone de missão e o id.</param>
    public void ShowContent(string? itemId, int quantity, string classId, int level, GameData? data)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            ShowEmpty();
            return;
        }

        _hasItem = true;
        _itemId = itemId;
        _quantity.Text = quantity > 1 ? quantity.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;

        if (data is not null && data.TryGetItem(itemId, out var item))
        {
            var usable = ItemUsability.CanUse(item, classId, level);
            _icon.Texture = ItemIconTextures.Get(ItemIcons.KeyFor(item));
            _icon.Modulate = usable ? Colors.White : UnusableModulate;
            _style.BgColor = usable ? BackgroundColor : UnusableColor;
            TooltipText = ItemTooltip.Build(item, quantity, classId, level, data);
        }
        else
        {
            _icon.Texture = ItemIconTextures.Get(ItemIcons.QuestKey);
            _icon.Modulate = Colors.White;
            _style.BgColor = BackgroundColor;
            TooltipText = itemId;
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left, DoubleClick: true })
        {
            DoubleClicked?.Invoke(SlotRef);
            AcceptEvent();
        }
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (!_hasItem)
        {
            return default;
        }

        var preview = new TextureRect
        {
            Texture = _icon.Texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            TextureFilter = TextureFilterEnum.Nearest,
            Size = new Vector2(IconSize, IconSize),
            Position = new Vector2(-IconSize / 2f, -IconSize / 2f),
        };
        var holder = new Control();
        holder.AddChild(preview);
        SetDragPreview(holder);

        return new Godot.Collections.Dictionary
        {
            [AreaKey] = (int)SlotRef.Area,
            [IndexKey] = SlotRef.Index,
            [ItemIdKey] = _itemId,
        };
    }

    /// <summary>
    /// Lê o id do item de um arrastar começado num <see cref="ItemSlotControl"/>,
    /// para a barra de ação reconhecer o item (ela só aceita consumível).
    /// </summary>
    public static bool TryReadDraggedItemId(Variant data, out string itemId)
    {
        itemId = string.Empty;
        if (data.VariantType != Variant.Type.Dictionary)
        {
            return false;
        }

        var dictionary = data.AsGodotDictionary();
        if (!dictionary.TryGetValue(ItemIdKey, out var id) || id.VariantType != Variant.Type.String)
        {
            return false;
        }

        itemId = id.AsString();
        return itemId.Length > 0;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => TryReadDrag(data, out _);

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (TryReadDrag(data, out var from))
        {
            Dropped?.Invoke(from, SlotRef);
        }
    }

    /// <summary>Lê a origem de um arrastar começado num <see cref="ItemSlotControl"/>.</summary>
    public static bool TryReadDrag(Variant data, out ItemSlotRef from)
    {
        from = default;
        if (data.VariantType != Variant.Type.Dictionary)
        {
            return false;
        }

        var dictionary = data.AsGodotDictionary();
        if (!dictionary.TryGetValue(AreaKey, out var area) || !dictionary.TryGetValue(IndexKey, out var index)
            || area.VariantType != Variant.Type.Int || index.VariantType != Variant.Type.Int)
        {
            return false;
        }

        from = new ItemSlotRef((ItemArea)area.AsInt32(), index.AsInt32());
        return true;
    }
}
