namespace Valdren.Shared.World;

/// <summary>
/// Regras puras da iluminação 2D das zonas, usadas pelo cliente: junta as
/// fontes de luz (pontos <c>luz</c> e tiles com <c>luz</c>), diz se a zona é
/// escura, escolhe as luzes que entram na câmera e calcula a oscilação. O
/// servidor não usa a luz. Valores provisórios em
/// <c>docs/design/2026-12-03-valores-provisorios-iluminacao.md</c>.
/// </summary>
public static class ZoneLights
{
    /// <summary>Raio do ponto <c>luz</c> (e do tile com <c>luz</c>) sem raio, em tiles. PROVISÓRIO: 4.</summary>
    public const int DefaultRadiusTiles = 4;

    /// <summary>Limiar de zona escura: luminância da <c>luz_ambiente</c> abaixo dele. PROVISÓRIO: 0,5.</summary>
    public const double DarkLuminanceThreshold = 0.5;

    /// <summary>Amplitude da oscilação da energia (± 8 %). PROVISÓRIO.</summary>
    public const double FlickerEnergyAmplitude = 0.08;

    /// <summary>Amplitude da oscilação da escala da textura (± 2 %). PROVISÓRIO.</summary>
    public const double FlickerScaleAmplitude = 0.02;

    /// <summary>Frequência do primeiro seno da oscilação, em Hz. PROVISÓRIO: 1,3.</summary>
    public const double FlickerSlowHz = 1.3;

    /// <summary>Frequência do segundo seno da oscilação, em Hz. PROVISÓRIO: 2,9.</summary>
    public const double FlickerFastHz = 2.9;

    /// <summary>
    /// Teto da compensação de legibilidade por canal (<see cref="ReadabilityCompensation"/>).
    /// PROVISÓRIO: 8, o bastante para um canal da luz ambiente de 32/255.
    /// </summary>
    public const float MaxReadabilityCompensation = 8f;

    /// <summary>Cor do ponto <c>luz</c> sem <c>cor</c>: <c>#FFB45A</c>, laranja quente. PROVISÓRIO.</summary>
    public static ZoneColor DefaultColor => new(0xFF, 0xB4, 0x5A);

    /// <summary>
    /// Junta as luzes da zona: primeiro os pontos <c>luz</c>
    /// (<see cref="ZoneMap.LightPoints"/>), na ordem do arquivo; depois uma luz
    /// no centro de cada célula, em qualquer camada de desenho presente, cujo
    /// tile tem <c>luz</c> (<see cref="ZoneTileset.LightTiles"/>), na ordem de
    /// desenho das camadas e por fileira. Os bits de espelhamento e rotação do
    /// GID não mudam nada (<see cref="ZoneAssets.SplitGid"/>).
    /// </summary>
    /// <param name="map">Mapa lido.</param>
    /// <param name="tilesets">Tilesets do mapa, na ordem de <see cref="ZoneMap.Tilesets"/>.</param>
    /// <param name="mapPath">Caminho do mapa, citado nas mensagens de erro.</param>
    /// <exception cref="ZoneFormatException">Algum GID não pertence a nenhum tileset do mapa.</exception>
    public static IReadOnlyList<ZoneLight> Collect(ZoneMap map, IReadOnlyList<ZoneTileset> tilesets, string mapPath)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(tilesets);
        ArgumentNullException.ThrowIfNull(mapPath);

        var lights = new List<ZoneLight>(map.LightPoints);
        if (!HasLightTiles(tilesets))
        {
            return lights;
        }

        const float half = TmjZoneReader.TileSize / 2f;
        foreach (var (_, layer) in map.DrawLayers())
        {
            for (var y = 0; y < layer.Height; y++)
            {
                for (var x = 0; x < layer.Width; x++)
                {
                    if (ZoneAssets.SplitGid(layer.GetGid(x, y), map.Tilesets, mapPath) is not { } tile
                        || tile.TilesetIndex >= tilesets.Count
                        || !tilesets[tile.TilesetIndex].LightTiles.TryGetValue(tile.LocalId, out var light))
                    {
                        continue;
                    }

                    lights.Add(new ZoneLight(
                        (x * TmjZoneReader.TileSize) + half,
                        (y * TmjZoneReader.TileSize) + half,
                        light.RadiusTiles,
                        light.Color));
                }
            }
        }

        return lights;
    }

    /// <summary>
    /// Diz se a zona é escura: tem <c>luz_ambiente</c> e a luminância dela
    /// fica abaixo de <see cref="DarkLuminanceThreshold"/>. Sem luz ambiente,
    /// é luz de dia.
    /// </summary>
    /// <param name="ambient">Luz ambiente da zona (<see cref="ZoneMap.AmbientLight"/>).</param>
    public static bool IsDark(ZoneColor? ambient) =>
        ambient is { } color && color.Luminance < DarkLuminanceThreshold;

    /// <summary>
    /// Escolhe as luzes a desenhar: as que tocam o retângulo da câmera
    /// aumentado pelo raio de cada uma (raio × 32 px), no máximo
    /// <paramref name="max"/>, as mais próximas do centro do retângulo
    /// primeiro; na mesma distância, fica a ordem da lista.
    /// </summary>
    /// <param name="lights">Luzes da zona (<see cref="Collect"/>).</param>
    /// <param name="left">Borda esquerda da câmera, em pixels de mundo.</param>
    /// <param name="top">Borda de cima da câmera, em pixels de mundo.</param>
    /// <param name="right">Borda direita da câmera, em pixels de mundo.</param>
    /// <param name="bottom">Borda de baixo da câmera, em pixels de mundo.</param>
    /// <param name="max">Quantidade máxima de luzes; 0 ou menos não escolhe nenhuma.</param>
    public static IReadOnlyList<ZoneLight> SelectVisible(
        IReadOnlyList<ZoneLight> lights, float left, float top, float right, float bottom, int max)
    {
        ArgumentNullException.ThrowIfNull(lights);

        if (max <= 0 || lights.Count == 0)
        {
            return Array.Empty<ZoneLight>();
        }

        var centerX = (left + right) / 2.0;
        var centerY = (top + bottom) / 2.0;
        var candidates = new List<(ZoneLight Light, double Distance, int Index)>();
        for (var i = 0; i < lights.Count; i++)
        {
            var light = lights[i];
            var reach = (double)light.RadiusTiles * TmjZoneReader.TileSize;
            if (light.X + reach < left || light.X - reach > right || light.Y + reach < top || light.Y - reach > bottom)
            {
                continue;
            }

            var dx = light.X - centerX;
            var dy = light.Y - centerY;
            candidates.Add((light, (dx * dx) + (dy * dy), i));
        }

        candidates.Sort((a, b) =>
        {
            var byDistance = a.Distance.CompareTo(b.Distance);
            return byDistance != 0 ? byDistance : a.Index.CompareTo(b.Index);
        });

        var count = Math.Min(max, candidates.Count);
        var chosen = new ZoneLight[count];
        for (var i = 0; i < count; i++)
        {
            chosen[i] = candidates[i].Light;
        }

        return chosen;
    }

    /// <summary>
    /// Fator da energia da luz no instante informado:
    /// 1 + <see cref="FlickerEnergyAmplitude"/> × a média de dois senos
    /// (<see cref="FlickerSlowHz"/> e <see cref="FlickerFastHz"/>), com a fase
    /// tirada da posição (cada chama oscila fora de sincronia, sempre igual
    /// para a mesma posição). Fica entre 0,92 e 1,08.
    /// </summary>
    /// <param name="seconds">Tempo, em segundos.</param>
    /// <param name="x">Posição horizontal da luz, em pixels.</param>
    /// <param name="y">Posição vertical da luz, em pixels.</param>
    public static double Flicker(double seconds, float x, float y) =>
        1.0 + (FlickerEnergyAmplitude * FlickerWave(seconds, x, y));

    /// <summary>
    /// Fator da escala da textura no instante informado, com a mesma onda de
    /// <see cref="Flicker"/>: entre 0,98 e 1,02.
    /// </summary>
    /// <param name="seconds">Tempo, em segundos.</param>
    /// <param name="x">Posição horizontal da luz, em pixels.</param>
    /// <param name="y">Posição vertical da luz, em pixels.</param>
    public static double FlickerScale(double seconds, float x, float y) =>
        1.0 + (FlickerScaleAmplitude * FlickerWave(seconds, x, y));

    /// <summary>
    /// Multiplicador por canal que desfaz a luz ambiente nos textos do mundo
    /// (nomes, marcadores e números de dano): 1 dividido pelo canal da cor, de
    /// 0 a 1, com teto <see cref="MaxReadabilityCompensation"/>. Sem luz
    /// ambiente, é (1, 1, 1).
    /// </summary>
    /// <param name="ambient">Luz ambiente da zona.</param>
    public static (float R, float G, float B) ReadabilityCompensation(ZoneColor? ambient)
    {
        if (ambient is not { } color)
        {
            return (1f, 1f, 1f);
        }

        return (Compensate(color.R), Compensate(color.G), Compensate(color.B));
    }

    private static float Compensate(byte channel) =>
        channel == 0 ? MaxReadabilityCompensation : Math.Min(MaxReadabilityCompensation, 255f / channel);

    private static bool HasLightTiles(IReadOnlyList<ZoneTileset> tilesets)
    {
        foreach (var tileset in tilesets)
        {
            if (tileset.LightTiles.Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Onda da oscilação, de −1 a 1: média de dois senos com a fase pela posição.</summary>
    private static double FlickerWave(double seconds, float x, float y)
    {
        // Fase determinística a partir da posição, entre 0 e 2π.
        var seed = Math.Sin((x * 12.9898) + (y * 78.233)) * 43758.5453;
        var phase = (seed - Math.Floor(seed)) * 2.0 * Math.PI;
        var slow = Math.Sin((2.0 * Math.PI * FlickerSlowHz * seconds) + phase);
        var fast = Math.Sin((2.0 * Math.PI * FlickerFastHz * seconds) + (phase * 1.7));
        return (slow + fast) / 2.0;
    }
}
