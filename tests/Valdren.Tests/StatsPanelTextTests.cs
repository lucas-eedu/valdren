using System.Globalization;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

public class StatsPanelTextTests
{
    private static readonly PlayerStatus Status = new(
        Level: 1,
        Experience: 0,
        CurrentHp: 100,
        MaxHp: 130,
        CurrentMp: 30,
        MaxMp: 30,
        PhysicalAttack: 18,
        MagicAttack: 3,
        PhysicalDefense: 16,
        MagicDefense: 6,
        AttackIntervalMs: 1500,
        AttackRangeTiles: 1,
        HpRegenTenths: 23,
        MpRegenTenths: 6);

    private static readonly string[] DkStart =
        ["espada-de-desbravador", "escudo-de-tabuas", "", "gibao-de-tharn", "calcas-de-lavrador", "", "botas-de-couro-cru", ""];

    private static readonly string[] Expected =
    [
        "Vida máxima 130 (+10)",
        "Mana máxima 30",
        "Ataque físico 18 (+3)",
        "Ataque mágico 3",
        "Defesa física 16 (+6)",
        "Defesa mágica 6",
        "Intervalo de ataque 1,5 s",
        "Alcance 1 tiles",
        "Regeneração de vida 2,3/s",
        "Regeneração de mana 0,6/s",
    ];

    [Fact]
    public void WithEquipment_ShowsTheBonuses()
    {
        Assert.Equal(Expected, StatsPanelText.Lines(Status, DkStart, TestGameData.Real));
    }

    [Fact]
    public void WithoutEquipment_ShowsOnlyTheTotals()
    {
        var lines = StatsPanelText.Lines(Status, new string?[8], TestGameData.Real);

        Assert.Equal("Vida máxima 130", lines[0]);
        Assert.Equal("Ataque físico 18", lines[2]);
        Assert.Equal("Defesa física 16", lines[4]);
        Assert.DoesNotContain(lines, l => l.Contains("(+", StringComparison.Ordinal));
    }

    [Fact]
    public void WithoutData_ShowsOnlyTheTotals()
    {
        Assert.DoesNotContain(
            StatsPanelText.Lines(Status, DkStart, null),
            l => l.Contains("(+", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownIds_CountZero()
    {
        var bonus = StatsPanelText.SumBonuses(["nao-existe", null, "carta-do-comprador"], TestGameData.Real);

        Assert.Equal(new ItemBonuses(), bonus);
    }

    [Fact]
    public void WholeNumbers_HaveNoDecimalPart()
    {
        var lines = StatsPanelText.Lines(
            Status with { AttackIntervalMs = 1000, HpRegenTenths = 20, MpRegenTenths = 0 }, [], TestGameData.Real);

        Assert.Equal("Intervalo de ataque 1 s", lines[6]);
        Assert.Equal("Regeneração de vida 2/s", lines[8]);
        Assert.Equal("Regeneração de mana 0/s", lines[9]);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    [InlineData("de-DE")]
    public void Formatting_DoesNotDependOnTheCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            CultureInfo.CurrentUICulture = new CultureInfo(culture);

            var lines = StatsPanelText.Lines(
                Status with { MaxHp = 1250, AttackIntervalMs = 1250 }, DkStart, TestGameData.Real);

            Assert.Equal("Vida máxima 1250 (+10)", lines[0]);
            Assert.Equal("Intervalo de ataque 1,25 s", lines[6]);
            Assert.Equal(Expected[8], lines[8]);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }
}
