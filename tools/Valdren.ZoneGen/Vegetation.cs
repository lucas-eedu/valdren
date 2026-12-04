namespace Valdren.ZoneGen;

/// <summary>Objeto colocado no mapa: nome e canto superior esquerdo, em tiles.</summary>
public sealed record PlacedObject(string Name, int X, int Y);

/// <summary>
/// Camadas <c>objetos</c> e <c>acima</c> em montagem: coloca objetos do
/// catálogo só em células livres e permitidas, e retira objetos inteiros.
/// </summary>
public sealed class ObjectPlacer
{
    private readonly int _width;
    private readonly int _height;
    private readonly int[] _owner;
    private readonly List<(WorldObject Object, int X, int Y, bool Alive)> _placed = new();

    /// <summary>Cria o montador sobre as camadas (que já podem ter tiles dos carimbos).</summary>
    public ObjectPlacer(int width, int height, uint[] objects, uint[] above, Mask forbidden)
    {
        _width = width;
        _height = height;
        Objects = objects;
        Above = above;
        Forbidden = forbidden;
        _owner = new int[width * height];
    }

    /// <summary>GIDs da camada <c>objetos</c>.</summary>
    public uint[] Objects { get; }

    /// <summary>GIDs da camada <c>acima</c>.</summary>
    public uint[] Above { get; }

    /// <summary>Células onde nenhuma célula de objeto pode entrar.</summary>
    public Mask Forbidden { get; }

    /// <summary>
    /// Coloca o objeto com a âncora (primeira célula da base) em (x, y), se
    /// todas as células dele ficam no mapa, fora de <see cref="Forbidden"/> e
    /// vazias em <c>objetos</c> e <c>acima</c>.
    /// </summary>
    public bool TryPlace(WorldObject obj, int anchorX, int anchorY)
    {
        var anchor = obj.Anchor;
        var ox = anchorX - anchor.Dx;
        var oy = anchorY - anchor.Dy;
        foreach (var cell in obj.Cells)
        {
            var x = ox + cell.Dx;
            var y = oy + cell.Dy;
            if (x < 0 || y < 0 || x >= _width || y >= _height || Forbidden[x, y])
            {
                return false;
            }

            var i = (y * _width) + x;
            if (Objects[i] != 0 || Above[i] != 0)
            {
                return false;
            }
        }

        _placed.Add((obj, ox, oy, true));
        foreach (var cell in obj.Cells)
        {
            var i = ((oy + cell.Dy) * _width) + ox + cell.Dx;
            if (cell.Above)
            {
                Above[i] = cell.Gid;
            }
            else
            {
                Objects[i] = cell.Gid;
            }

            _owner[i] = _placed.Count;
        }

        return true;
    }

    /// <summary>Índice do objeto cuja célula da base está em (x, y), ou -1.</summary>
    public int BaseOwnerAt(int x, int y)
    {
        var index = _owner[(y * _width) + x] - 1;
        if (index < 0)
        {
            return -1;
        }

        var (obj, ox, oy, _) = _placed[index];
        return obj.Cells.Any(c => c.IsBase && ox + c.Dx == x && oy + c.Dy == y) ? index : -1;
    }

    /// <summary>Retira o objeto inteiro.</summary>
    public void Remove(int index)
    {
        var (obj, ox, oy, alive) = _placed[index];
        if (!alive)
        {
            return;
        }

        foreach (var cell in obj.Cells)
        {
            var i = ((oy + cell.Dy) * _width) + ox + cell.Dx;
            Objects[i] = 0;
            Above[i] = 0;
            _owner[i] = 0;
        }

        _placed[index] = (obj, ox, oy, false);
    }

    /// <summary>Células da base dos objetos colocados.</summary>
    public Mask BaseMask()
    {
        var mask = new Mask(_width, _height);
        foreach (var (obj, ox, oy, alive) in _placed)
        {
            if (!alive)
            {
                continue;
            }

            foreach (var cell in obj.Cells.Where(c => c.IsBase))
            {
                mask[ox + cell.Dx, oy + cell.Dy] = true;
            }
        }

        return mask;
    }

    /// <summary>Quantos objetos já entraram (inclusive os retirados); o próximo terá este índice.</summary>
    public int Count => _placed.Count;

    /// <summary>O objeto de índice <paramref name="index"/> continua no mapa (não foi retirado).</summary>
    public bool IsAlive(int index) => _placed[index].Alive;

    /// <summary>Objeto de índice <paramref name="index"/>: nome e canto superior esquerdo.</summary>
    public PlacedObject At(int index) => new(_placed[index].Object.Name, _placed[index].X, _placed[index].Y);

    /// <summary>Objetos colocados e não retirados, na ordem em que entraram.</summary>
    public IReadOnlyList<PlacedObject> Placed() =>
        _placed.Where(p => p.Alive).Select(p => new PlacedObject(p.Object.Name, p.X, p.Y)).ToList();
}

/// <summary>Vegetação por densidade: florestas e objetos soltos no campo.</summary>
public static class Vegetation
{
    private const ulong ChannelVegetation = 0xC00;

    /// <summary>
    /// Floresta: faixa de <c>bordaFloresta</c> tiles na borda do mapa e as
    /// áreas <c>florestas</c> da zona.
    /// </summary>
    public static Mask ForestMask(ZoneConfig config)
    {
        var border = config.Vegetation.ForestBorder;
        var mask = new Mask(config.Width, config.Height);
        for (var y = 0; y < config.Height; y++)
        {
            for (var x = 0; x < config.Width; x++)
            {
                mask[x, y] = x < border || y < border || x >= config.Width - border || y >= config.Height - border
                    || config.Forests.Any(f => f.Contains(x, y));
            }
        }

        return mask;
    }

    /// <summary>Células das clareiras da zona.</summary>
    public static Mask ClearingMask(ZoneConfig config)
    {
        var mask = new Mask(config.Width, config.Height);
        for (var y = 0; y < config.Height; y++)
        {
            for (var x = 0; x < config.Width; x++)
            {
                mask[x, y] = config.Clearings.Any(c => c.Contains(x, y));
            }
        }

        return mask;
    }

    /// <summary>
    /// Borda de clareira (#225): anel de <paramref name="width"/> tiles em
    /// volta das clareiras, fora de todas elas. Com largura 0, vazia.
    /// </summary>
    public static Mask ClearingBorderMask(Mask clearings, int width) =>
        width <= 0 ? new Mask(clearings.Width, clearings.Height) : clearings.Dilate(width).Except(clearings);

    /// <summary>
    /// Em ordem de linha, um hash da célula com a semente decide se ela é
    /// âncora (com a densidade da floresta ou do campo) e qual objeto da lista
    /// ponderada entra. Fora da floresta, a célula da
    /// <paramref name="clearingBorder"/> usa a lista da floresta com a
    /// densidade <paramref name="clearingBorderDensity"/> (árvores em volta
    /// das áreas abertas).
    /// </summary>
    public static void Place(ObjectPlacer placer, ZoneConfig config, WorldObjectCatalog catalog, Mask forest, ulong seed, Mask? clearingBorder = null, double clearingBorderDensity = 0)
    {
        var settings = config.Vegetation;
        for (var y = 0; y < config.Height; y++)
        {
            for (var x = 0; x < config.Width; x++)
            {
                var inForest = forest[x, y];
                var inBorder = !inForest && clearingBorder is not null && clearingBorder[x, y];
                var list = inForest || inBorder ? settings.ForestObjects : settings.FieldObjects;
                var density = inForest ? settings.ForestDensity : inBorder ? clearingBorderDensity : settings.FieldDensity;
                if (list.Count == 0)
                {
                    continue;
                }

                var hash = Noise.Hash(x, y, seed, ChannelVegetation);
                var chance = (hash >> 11) * (1.0 / 9007199254740992.0);
                if (chance >= density)
                {
                    continue;
                }

                var obj = catalog.Find(Pick(list, hash & 0xFFFFFFFFUL))!;
                placer.TryPlace(obj, x, y);
            }
        }
    }

    /// <summary>Nome escolhido da lista ponderada pelo valor dado.</summary>
    public static string Pick(IReadOnlyList<WeightedObject> list, ulong value)
    {
        var total = 0;
        foreach (var item in list)
        {
            total += item.Weight;
        }

        var pick = (int)(value % (ulong)total);
        foreach (var item in list)
        {
            if (pick < item.Weight)
            {
                return item.Name;
            }

            pick -= item.Weight;
        }

        return list[^1].Name;
    }
}

/// <summary>
/// Densidade mínima: nenhuma janela de N×N fora das clareiras pode ser só
/// grama lisa.
/// </summary>
public static class Density
{
    /// <summary>
    /// Janelas (canto superior esquerdo, em ordem de linha) que falham: as N×N
    /// células são grama lisa (tile de <c>gramaBase</c> no <c>chao</c> e nada
    /// em <c>chao_2</c>, <c>decoracao</c>, <c>objetos</c> e <c>acima</c>) e
    /// nenhuma está numa clareira. Usa somas acumuladas.
    /// </summary>
    public static List<(int X, int Y)> FailingWindows(
        int width,
        int height,
        int window,
        uint[] ground,
        uint[] ground2,
        uint[] decoration,
        uint[] objects,
        uint[] above,
        IReadOnlyList<int> grassBase,
        Mask clearings)
    {
        var failing = new List<(int X, int Y)>();
        if (window > width || window > height)
        {
            return failing;
        }

        var stride = width + 1;
        var sums = new int[stride * (height + 1)];
        for (var y = 0; y < height; y++)
        {
            var row = 0;
            for (var x = 0; x < width; x++)
            {
                var i = (y * width) + x;
                var smooth = ground[i] != 0 && grassBase.Contains((int)ground[i] - 1)
                    && ground2[i] == 0 && decoration[i] == 0 && objects[i] == 0 && above[i] == 0
                    && !clearings[x, y];
                row += smooth ? 1 : 0;
                sums[((y + 1) * stride) + x + 1] = sums[(y * stride) + x + 1] + row;
            }
        }

        var full = window * window;
        for (var y = 0; y + window <= height; y++)
        {
            for (var x = 0; x + window <= width; x++)
            {
                var total = sums[((y + window) * stride) + x + window] - sums[(y * stride) + x + window]
                    - sums[((y + window) * stride) + x] + sums[(y * stride) + x];
                if (total == full)
                {
                    failing.Add((x, y));
                }
            }
        }

        return failing;
    }

    /// <summary>Janelas que falham no mapa gerado.</summary>
    public static List<(int X, int Y)> FailingWindows(GeneratedZone zone, TerrainBlocks blocks) =>
        FailingWindows(
            zone.Width,
            zone.Height,
            zone.DensityWindow,
            zone.Ground,
            zone.Ground2,
            zone.Decoration,
            zone.Objects,
            zone.Above,
            blocks.GrassBase,
            zone.Clearings);
}
