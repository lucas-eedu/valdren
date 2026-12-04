using Valdren.Shared;

namespace Valdren.Tests;

public class ZoneDisplayNamesTests
{
    private static readonly string ZonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

    [Theory]
    [InlineData("vila-de-tharn", "Vila de Tharn")]
    [InlineData("pastos-do-moinho", "Pastos do Moinho")]
    [InlineData("vau-do-tharn", "Vau do Tharn")]
    [InlineData("colinas-do-vigia", "Colinas do Vigia")]
    [InlineData("granjas-queimadas", "Granjas Queimadas")]
    [InlineData("orla-da-mata", "Orla da Mata")]
    [InlineData("pedreira-velha", "Pedreira Velha")]
    [InlineData("guarnicao-caida", "Guarnição Caída")]
    public void KnownZones_HaveDisplayName(string zoneId, string expected)
    {
        Assert.True(ZoneDisplayNames.TryGet(zoneId, out var name));
        Assert.Equal(expected, name);
        Assert.Equal(expected, ZoneDisplayNames.For(zoneId));
    }

    [Fact]
    public void EveryZoneInData_HasDisplayName()
    {
        var zoneIds = Directory.GetFiles(ZonesDir, "*.tmj").Select(Path.GetFileNameWithoutExtension).ToList();

        Assert.NotEmpty(zoneIds);
        foreach (var zoneId in zoneIds)
        {
            Assert.True(ZoneDisplayNames.TryGet(zoneId, out _), $"Sem nome de exibição para {zoneId}.");
        }
    }

    [Theory]
    [InlineData("bosque-de-ysmer")]
    [InlineData("zona-teste")]
    [InlineData("")]
    public void UnknownZone_ReturnsOwnId(string zoneId)
    {
        Assert.False(ZoneDisplayNames.TryGet(zoneId, out _));
        Assert.Equal(zoneId, ZoneDisplayNames.For(zoneId));
    }
}
