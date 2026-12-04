using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Shops;

namespace Valdren.Tests;

/// <summary>Regras puras da loja de jogador (#237): título, validação das entradas, total e taxa.</summary>
public class ShopRulesTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Sword = "espada-de-desbravador";
    private const string QuestItem = "carta-do-comprador";
    private const string Gold = "ouro";

    private readonly Inventory _inventory = new(TestGameData.Real);

    private ShopRejectReason? Validate(PlayerShopKind kind, params ShopListing[] listings) =>
        ShopRules.ValidateListings(kind, listings, _inventory, TestGameData.Real);

    [Theory]
    [InlineData("  Poções baratas  ", "Poções baratas")]
    [InlineData("A", "A")]
    [InlineData("123456789012345678901234", "123456789012345678901234")]
    public void NormalizeTitle_TrimsAndAccepts(string title, string expected)
    {
        Assert.True(ShopRules.NormalizeTitle(title, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    [InlineData("1234567890123456789012345")]
    [InlineData("Loja\tboa")]
    [InlineData("Loja\nboa")]
    public void NormalizeTitle_RejectsEmptyLongOrControl(string? title)
    {
        Assert.False(ShopRules.NormalizeTitle(title, out var normalized));
        Assert.Equal(string.Empty, normalized);
    }

    [Fact]
    public void Validate_AcceptsASellShopWithTheItems()
    {
        Assert.True(_inventory.TryAdd(Tonic, 5).Success);
        Assert.True(_inventory.TryAdd(Sword, 1).Success);

        Assert.Null(Validate(PlayerShopKind.Sell, new ShopListing(Tonic, 5, 10), new ShopListing(Sword, 1, 500)));
    }

    [Fact]
    public void Validate_AcceptsABuyShopWithTheGold()
    {
        Assert.True(_inventory.TryAdd(Gold, 150).Success);

        Assert.Null(Validate(PlayerShopKind.Buy, new ShopListing(Tonic, 10, 10), new ShopListing(Sword, 1, 50)));
    }

    [Theory]
    [InlineData(PlayerShopKind.Unknown)]
    [InlineData((PlayerShopKind)9)]
    public void Validate_InvalidKind_First(PlayerShopKind kind)
    {
        Assert.Equal(ShopRejectReason.InvalidKind, Validate(kind));
    }

    [Theory]
    [InlineData(PlayerShopKind.Sell)]
    [InlineData(PlayerShopKind.Buy)]
    public void Validate_RejectsInTheOrderOfTheCriteria(PlayerShopKind kind)
    {
        // Sem entradas.
        Assert.Equal(ShopRejectReason.NoListings, Validate(kind));
        Assert.Equal(
            ShopRejectReason.NoListings,
            ShopRules.ValidateListings(kind, null, _inventory, TestGameData.Real));

        // Mais de 8 (vence as outras recusas das entradas).
        var nine = Enumerable.Range(0, 9).Select(_ => new ShopListing(QuestItem, 0, 0)).ToArray();
        Assert.Equal(ShopRejectReason.TooManyListings, Validate(kind, nine));

        // Quantidade antes de preço, total, item e repetição.
        Assert.Equal(
            ShopRejectReason.InvalidQuantity,
            Validate(kind, new ShopListing(QuestItem, 1, 0), new ShopListing(QuestItem, 0, 1)));

        // Preço antes de total, item e repetição.
        Assert.Equal(
            ShopRejectReason.InvalidPrice,
            Validate(kind, new ShopListing(QuestItem, 1, 1), new ShopListing(QuestItem, 1, 0)));
        Assert.Equal(ShopRejectReason.InvalidPrice, Validate(kind, new ShopListing(Tonic, 1, 10_000_001)));

        // Total por entrada acima de 1.000.000.000, antes de item.
        Assert.Equal(ShopRejectReason.TotalTooHigh, Validate(kind, new ShopListing(QuestItem, 101, 10_000_000)));
        Assert.Null(ShopRulesTotalOnlyCheck(kind));

        // Item inexistente, de missão ou o próprio ouro, antes da repetição.
        Assert.Equal(ShopRejectReason.ItemNotTradable, Validate(kind, new ShopListing("nao-existe", 1, 1)));
        Assert.Equal(
            ShopRejectReason.ItemNotTradable,
            Validate(kind, new ShopListing(Tonic, 1, 1), new ShopListing(Tonic, 1, 1), new ShopListing(QuestItem, 1, 1)));
        Assert.Equal(ShopRejectReason.ItemNotTradable, Validate(kind, new ShopListing(Gold, 1, 1)));

        // Repetido, antes da conferência do inventário (vazio).
        Assert.Equal(
            ShopRejectReason.DuplicateItem,
            Validate(kind, new ShopListing(Tonic, 1, 1), new ShopListing(Tonic, 2, 1)));

        // Por fim o inventário: item na venda, ouro na compra.
        Assert.Equal(
            kind == PlayerShopKind.Sell ? ShopRejectReason.NotEnough : ShopRejectReason.NotEnoughGold,
            Validate(kind, new ShopListing(Tonic, 1, 1)));
    }

    /// <summary>Exatamente 1.000.000.000 numa entrada passa da regra de total (o inventário decide o resto).</summary>
    private ShopRejectReason? ShopRulesTotalOnlyCheck(PlayerShopKind kind)
    {
        var inventory = new Inventory(TestGameData.Real);
        Assert.True(inventory.TryAdd(Tonic, 100).Success);
        Assert.True(inventory.TryAdd(Gold, 1_000_000_000).Success);
        return ShopRules.ValidateListings(kind, [new ShopListing(Tonic, 100, 10_000_000)], inventory, TestGameData.Real);
    }

    [Fact]
    public void Validate_NullEntry_IsInvalidQuantity()
    {
        Assert.Equal(ShopRejectReason.InvalidQuantity, Validate(PlayerShopKind.Sell, [null!]));
    }

    [Fact]
    public void Validate_Sell_CountsAllStacksOfTheItem()
    {
        Assert.True(_inventory.TryAdd(Tonic, 60).Success);

        Assert.Null(Validate(PlayerShopKind.Sell, new ShopListing(Tonic, 60, 1)));
        Assert.Equal(ShopRejectReason.NotEnough, Validate(PlayerShopKind.Sell, new ShopListing(Tonic, 61, 1)));
    }

    [Fact]
    public void Validate_Buy_NeedsGoldForTheSumOfAllEntries()
    {
        Assert.True(_inventory.TryAdd(Gold, 149).Success);

        Assert.Equal(
            ShopRejectReason.NotEnoughGold,
            Validate(PlayerShopKind.Buy, new ShopListing(Tonic, 10, 10), new ShopListing(Sword, 1, 50)));
    }

    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(1L, 0L)]
    [InlineData(49L, 0L)]
    [InlineData(50L, 1L)]
    [InlineData(99L, 1L)]
    [InlineData(100L, 2L)]
    [InlineData(1_000_000_000L, 20_000_000L)]
    public void Tax_IsTwoPercentRoundedDown(long total, long tax)
    {
        Assert.Equal(tax, ShopRules.Tax(total));
    }

    [Fact]
    public void Total_IsComputedInLong()
    {
        Assert.Equal(20_000_000_000L, ShopRules.Total(10_000_000, 2000));
        Assert.Equal(30L, ShopRules.Total(10, 3));
    }

    [Fact]
    public void IsListable_ExcludesQuestItemsAndGold()
    {
        Assert.True(TestGameData.Real.TryGetItem(Tonic, out var tonic));
        Assert.True(TestGameData.Real.TryGetItem(QuestItem, out var quest));
        Assert.True(TestGameData.Real.TryGetItem(Gold, out var gold));

        Assert.True(ShopRules.IsListable(tonic));
        Assert.False(ShopRules.IsListable(quest));
        Assert.False(ShopRules.IsListable(gold));
    }
}
