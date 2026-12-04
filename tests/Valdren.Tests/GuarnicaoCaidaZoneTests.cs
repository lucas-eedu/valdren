using System.Globalization;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A Guarnição Caída (issue #239), zona difícil de grupo dos níveis 26 a 30,
/// gerada pelo gerador v2 a partir de <c>data/geracao/zonas/guarnicao-caida.json</c>:
/// ligada só à Pedreira Velha pela borda sul, com bandos de cavaleiros e
/// besteiros mortos e o bônus de grupo nas propriedades do mapa. Posições,
/// níveis, bandos e bônus são provisórios (ver
/// <c>docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md</c>).
/// </summary>
public class GuarnicaoCaidaZoneTests
{
    private const string Guarnicao = "guarnicao-caida";
    private const string Pedreira = "pedreira-velha";
    private const string Cavaleiro = "cavaleiro-morto";
    private const string Besteiro = "besteiro-morto";

    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    private static ZoneMap Load() => VilaDeTharnZoneTests.LoadCombined(Guarnicao);

    [Fact]
    public void Guarnicao_Has96x96Tiles_ComesFromGeneratorV2_IsProvisional_NotSafe_AndGrey()
    {
        var map = Load();
        Assert.Equal((96, 96), (map.Grid.Width, map.Grid.Height));
        Assert.False(map.IsSafe);

        using var document = HuntingZoneChecks.ZoneJson(Guarnicao);
        using var config = HuntingZoneChecks.Config(Guarnicao);
        var root = document.RootElement;
        Assert.Equal("v2", HuntingZoneChecks.Property(root, "gerador"));
        Assert.Equal("True", HuntingZoneChecks.Property(root, "provisorio"));
        Assert.Equal(
            config.RootElement.GetProperty("semente").GetInt32().ToString(CultureInfo.InvariantCulture),
            HuntingZoneChecks.Property(root, "semente"));
        Assert.Null(HuntingZoneChecks.Property(root, "segura"));
        Assert.Null(HuntingZoneChecks.Property(root, "ajustada_a_mao"));
        Assert.Equal("color", HuntingZoneChecks.PropertyType(root, "luz_ambiente"));

        Assert.True(config.RootElement.GetProperty("provisorio").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(config.RootElement.GetProperty("nota").GetString()));
        Assert.False(config.RootElement.TryGetProperty("segura", out _));

        // Cinzento: luminância de 0,5 a 0,75.
        var light = Assert.NotNull(map.AmbientLight);
        var luminance = ((0.2126 * light.R) + (0.7152 * light.G) + (0.0722 * light.B)) / 255.0;
        Assert.InRange(luminance, 0.5, 0.75);
    }

    [Fact]
    public void PartyBonus_IsThirtyExperienceAndFiftyLoot_AsIntProperties()
    {
        using var document = HuntingZoneChecks.ZoneJson(Guarnicao);
        var root = document.RootElement;
        Assert.Equal("int", HuntingZoneChecks.PropertyType(root, TmjZoneReader.PartyBonusExperienceProperty));
        Assert.Equal("int", HuntingZoneChecks.PropertyType(root, TmjZoneReader.PartyBonusLootProperty));
        Assert.Equal("30", HuntingZoneChecks.Property(root, TmjZoneReader.PartyBonusExperienceProperty));
        Assert.Equal("50", HuntingZoneChecks.Property(root, TmjZoneReader.PartyBonusLootProperty));

        Assert.Equal(new ZonePartyBonus(30, 50), Load().PartyBonus);
    }

    [Fact]
    public void NoOtherZone_HasThePartyBonusProperties()
    {
        foreach (var file in Directory.GetFiles(ZonesDir, "*.tmj"))
        {
            var id = Path.GetFileNameWithoutExtension(file);
            if (id == Guarnicao)
            {
                continue;
            }

            var text = File.ReadAllText(file);
            Assert.DoesNotContain(TmjZoneReader.PartyBonusExperienceProperty, text, StringComparison.Ordinal);
            Assert.DoesNotContain(TmjZoneReader.PartyBonusLootProperty, text, StringComparison.Ordinal);
            Assert.Equal(default, TmjZoneReader.ReadFile(file).PartyBonus);
        }
    }

    [Fact]
    public void HasOnlyTheSouthExit_ToThePedreira_NotReserved()
    {
        var map = Load();
        var exit = Assert.Single(map.Exits);
        Assert.Equal((44, 94, 8, 2, Pedreira, 48, 4), (exit.X, exit.Y, exit.Width, exit.Height, exit.DestinationZone, exit.DestinationX, exit.DestinationY));
        Assert.Equal(new[] { "saida_pedreira" }, HuntingZoneChecks.ExitNames(Guarnicao));
        Assert.False(TharnDraftZonesTests.ReservedByDestination(Guarnicao)[Pedreira]);
    }

    [Fact]
    public void Arrival_FromThePedreira_IsFree_InFrontOfTheWayBack()
    {
        var arrivals = Arrivals();
        Assert.Equal(new[] { (48, 91) }, arrivals);
        HuntingZoneChecks.AssertArrivals(Load(), arrivals, [Pedreira]);
    }

    [Fact]
    public void Points_AreFreeOutsideExits_AndReachableFromTheArrival()
    {
        HuntingZoneChecks.AssertPointsReachable(Load(), Arrivals());
    }

    [Fact]
    public void MonsterPoints_SpawnAreasDoNotOverlap_WanderAreaIsFreeInsideOutsideExitsAndTheArrivalInterest()
    {
        HuntingZoneChecks.AssertMonsterAreas(Load(), Arrivals());
    }

    /// <summary>
    /// Só cavaleiros (bandos de 3 a 4) e besteiros (bandos de 2 a 3), dos
    /// níveis 26 a 30 (os besteiros de 27 a 30), com o tamanho de grupo nos dados.
    /// </summary>
    [Fact]
    public void Monsters_AreOnlyKnightsAndCrossbowmen_InBands()
    {
        var points = Load().Points.Where(p => p.Type == ZonePointType.Monster).ToArray();
        Assert.DoesNotContain(Load().Points, p => p.Type != ZonePointType.Monster);
        Assert.All(points, p => Assert.Contains(p.Id, new[] { Cavaleiro, Besteiro }));
        Assert.All(points, p => Assert.InRange(p.Level!.Value, 26, 30));

        Assert.True(TestGameData.Real.TryGetMonster(Cavaleiro, out var knight));
        Assert.True(TestGameData.Real.TryGetMonster(Besteiro, out var crossbow));
        Assert.Equal((3, 4), (knight.MinGroupSize, knight.MaxGroupSize));
        Assert.Equal((2, 3), (crossbow.MinGroupSize, crossbow.MaxGroupSize));

        var knights = points.Where(p => p.Id == Cavaleiro).ToArray();
        var crossbows = points.Where(p => p.Id == Besteiro).ToArray();
        Assert.Equal(6, knights.Length);
        Assert.Equal(4, crossbows.Length);
        Assert.All(knights, p => Assert.InRange(p.Quantity, 3, 4));
        Assert.All(crossbows, p => Assert.InRange(p.Quantity, 2, 3));
        Assert.InRange(knights.Sum(p => p.Quantity), 18, 24);
        Assert.InRange(crossbows.Sum(p => p.Quantity), 8, 12);
        Assert.All(crossbows, p => Assert.InRange(p.Level!.Value, 27, 30));
    }

    /// <summary>A chegada na Guarnição: da Pedreira, lida da saída dela.</summary>
    private static (int X, int Y)[] Arrivals() =>
        [.. new[] { Pedreira }
            .Select(z => Assert.Single(VilaDeTharnZoneTests.LoadCombined(z).Exits, e => e.DestinationZone == Guarnicao))
            .Select(e => (e.DestinationX, e.DestinationY))];
}
