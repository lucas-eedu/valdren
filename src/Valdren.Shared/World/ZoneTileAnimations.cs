namespace Valdren.Shared.World;

/// <summary>
/// Plano puro das animações de tiles para o cliente. O Godot só anima quadros
/// contíguos no atlas e não deixa os quadros serem usados como tiles soltos;
/// por isso cada tile animado vira uma tira própria (uma fonte de atlas nova
/// com os quadros lado a lado) e os tiles originais continuam usáveis.
/// </summary>
public static class ZoneTileAnimations
{
    /// <summary>
    /// Monta uma tira por tile animado, em ordem de tileset e depois de id
    /// local. O <see cref="ZoneTileStrip.SourceId"/> começa em
    /// <c>tilesets.Count</c> e cresce de 1 em 1, sem colidir com as fontes
    /// 0..n−1 dos tilesets. Sem animações, a lista sai vazia.
    /// </summary>
    /// <param name="tilesets">Tilesets do mapa, na ordem da lista do mapa.</param>
    public static IReadOnlyList<ZoneTileStrip> Plan(IReadOnlyList<ZoneTileset> tilesets)
    {
        ArgumentNullException.ThrowIfNull(tilesets);

        var strips = new List<ZoneTileStrip>();
        var nextSource = tilesets.Count;
        for (var i = 0; i < tilesets.Count; i++)
        {
            var animations = tilesets[i].Animations;
            var ids = new List<int>(animations.Keys);
            ids.Sort();
            foreach (var id in ids)
            {
                strips.Add(new ZoneTileStrip(i, id, nextSource, animations[id]));
                nextSource++;
            }
        }

        return strips;
    }

    /// <summary>Duração do quadro em segundos (<c>DurationMs / 1000</c>).</summary>
    /// <param name="frame">Quadro da animação.</param>
    public static double FrameSeconds(ZoneTileFrame frame) => frame.DurationMs / 1000.0;
}
