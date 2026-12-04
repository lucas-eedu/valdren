using Valdren.Shared.World;

namespace Valdren.Shared.Audio;

/// <summary>
/// Escolhe a música e o ambiente que tocam (#273): os da zona, os do padrão
/// da região para zona fora da tabela, e a música de chefe (com o ambiente da
/// zona) quando há um chefe vivo perto do jogador.
/// </summary>
public static class SoundMusicSelector
{
    /// <summary>
    /// Alcance, em tiles (Chebyshev), em que um chefe vivo troca a música.
    /// PROVISÓRIO: 12, o mesmo alcance do som posicional.
    /// </summary>
    public const int BossRadiusTiles = 12;

    /// <summary>Zona das telas de entrada (login, lista e criação de personagem).</summary>
    public const string LoginZone = "login";

    /// <summary>A música e o ambiente de uma zona.</summary>
    /// <param name="data">A tabela de sons.</param>
    /// <param name="zoneId">Id da zona (ou <see cref="LoginZone"/>).</param>
    /// <param name="bossNearby">Se há um chefe vivo perto do jogador.</param>
    public static ZoneSound Choose(SoundData data, string zoneId, bool bossNearby)
    {
        var zone = data.Zones.TryGetValue(zoneId, out var found) ? found : data.Default;
        return bossNearby ? zone with { Music = data.BossMusic } : zone;
    }

    /// <summary>Se algum chefe está a até <paramref name="radiusTiles"/> tiles do jogador.</summary>
    /// <param name="selfX">Coluna do jogador.</param>
    /// <param name="selfY">Fileira do jogador.</param>
    /// <param name="bosses">Tiles dos chefes vivos visíveis.</param>
    /// <param name="radiusTiles">Alcance, em tiles.</param>
    public static bool IsBossNearby(int selfX, int selfY, IEnumerable<(int X, int Y)> bosses, int radiusTiles) =>
        bosses.Any(boss => TileDistance.Chebyshev(selfX, selfY, boss.X, boss.Y) <= radiusTiles);
}
