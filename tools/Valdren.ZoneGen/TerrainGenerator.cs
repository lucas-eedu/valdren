namespace Valdren.ZoneGen;

/// <summary>
/// Falha do gerador que a configuração não deixa resolver (por exemplo, um
/// ponto que continua inalcançável depois de abrir passagens). Vira o código
/// de saída 2.
/// </summary>
public sealed class GenerationException : Exception
{
    /// <summary>Cria o erro.</summary>
    public GenerationException(string message)
        : base(message)
    {
    }
}

/// <summary>Uma mancha já limpa e o bloco dela.</summary>
public sealed record PatchResult(string Block, Mask Mask);

/// <summary>Resultado do gerador: as camadas e as máscaras usadas para montá-las.</summary>
public sealed class GeneratedZone
{
    /// <summary>Configuração da zona.</summary>
    public required ZoneConfig Config { get; init; }

    /// <summary>Largura, em tiles.</summary>
    public int Width => Config.Width;

    /// <summary>Altura, em tiles.</summary>
    public int Height => Config.Height;

    /// <summary>GIDs da camada <c>chao</c> (firstgid 1).</summary>
    public required uint[] Ground { get; init; }

    /// <summary>GIDs da camada <c>chao_2</c>.</summary>
    public required uint[] Ground2 { get; init; }

    /// <summary>GIDs da camada <c>decoracao</c> (rampas).</summary>
    public required uint[] Decoration { get; init; }

    /// <summary>GIDs da camada <c>colisao</c> (borda dos platôs).</summary>
    public required uint[] Collision { get; init; }

    /// <summary>Água final, no <c>chao</c>.</summary>
    public required Mask Water { get; init; }

    /// <summary>Areia final (margem, travessias e passagens), no <c>chao_2</c>.</summary>
    public required Mask Sand { get; init; }

    /// <summary>Platôs finais (topo e borda), no <c>chao_2</c>.</summary>
    public required Mask Plateau { get; init; }

    /// <summary>Borda dos platôs (anel de 1 tile), bloqueada fora das rampas.</summary>
    public required Mask PlateauRing { get; init; }

    /// <summary>Rampas finais, na <c>decoracao</c>.</summary>
    public required Mask Ramps { get; init; }

    /// <summary>Manchas finais, no <c>chao_2</c>, na ordem de prioridade.</summary>
    public required IReadOnlyList<PatchResult> Patches { get; init; }

    /// <summary>Grade combinada: água (tiles <c>colide</c>) e borda dos platôs.</summary>
    public required Mask Blocked { get; init; }

    /// <summary>Quantas passagens o alcance precisou abrir.</summary>
    public required int PassagesOpened { get; init; }
}

/// <summary>
/// Monta o terreno base de uma zona: grama com variações, manchas, água
/// (rios, riachos, lagos e travessias), margem de areia, platôs com borda
/// bloqueada e rampas, proteção das saídas e dos pontos e alcance.
/// </summary>
public sealed class TerrainGenerator
{
    private const ulong ChannelGrass = 0x100;
    private const ulong ChannelPatch = 0x200;
    private const ulong ChannelRiverWidth = 0x300;
    private const ulong ChannelShore = 0x400;
    private const ulong ChannelLake = 0x500;
    private const ulong ChannelPlateau = 0x600;
    private const ulong ChannelRamp = 0x700;
    private const ulong ChannelSand = 0x800;
    private const ulong ChannelPaint = 0x900;
    private const int MaxPassageRounds = 40;

    private readonly TerrainSettings _settings;
    private readonly TerrainBlocks _blocks;
    private readonly ZoneConfig _config;
    private readonly ulong _seed;
    private readonly int _width;
    private readonly int _height;

    // Máscaras brutas, antes da limpeza; as passagens mexem nelas.
    private readonly Mask _water;
    private readonly Mask _forcedSand;
    private readonly List<Mask> _plateaus = new();
    private readonly Mask _extraRamps;
    private readonly List<Mask> _patches = new();

    private TerrainGenerator(TerrainSettings settings, TerrainBlocks blocks, ZoneConfig config)
    {
        _settings = settings;
        _blocks = blocks;
        _config = config;
        _seed = unchecked((ulong)(long)config.Seed);
        _width = config.Width;
        _height = config.Height;
        _water = new Mask(_width, _height);
        _forcedSand = new Mask(_width, _height);
        _extraRamps = new Mask(_width, _height);
    }

    /// <summary>Gera a zona.</summary>
    /// <exception cref="GenerationException">Algum alvo continua inalcançável.</exception>
    public static GeneratedZone Generate(TerrainSettings settings, TerrainBlocks blocks, ZoneConfig config) =>
        new TerrainGenerator(settings, blocks, config).Run();

    private GeneratedZone Run()
    {
        BuildWater();
        BuildPlateaus();
        BuildPatches();
        ApplyProtections();

        var passages = 0;
        Composition composition;
        while (true)
        {
            composition = Compose();
            var (label, cells) = FirstUnreachable(composition);
            if (label is null)
            {
                break;
            }

            if (passages >= MaxPassageRounds)
            {
                throw new GenerationException($"{label} continua inalcançável depois de abrir {passages} passagens.");
            }

            var reached = Reachability.Flood(composition.Blocked, Origin());
            var path = Reachability.CheapestPath(composition.Blocked, reached, cells);
            if (path.Count == 0)
            {
                throw new GenerationException($"{label} é inalcançável e não há caminho dentro do mapa até esse alvo.");
            }

            OpenPassage(composition, path);
            passages++;
        }

        return Paint(composition, passages);
    }

    // ---------------------------------------------------------------- água

    private void BuildWater()
    {
        for (var i = 0; i < _config.Rivers.Count; i++)
        {
            BuildRiver(_config.Rivers[i], (ulong)i);
        }

        for (var i = 0; i < _config.Lakes.Count; i++)
        {
            BuildLake(_config.Lakes[i], (ulong)i);
        }
    }

    private void BuildRiver(RiverConfig river, ulong index)
    {
        var line = new Polyline(river.Points);
        var amplitude = Math.Min(_settings.ShoreIrregularity / 2.0, river.Width.Min / 4.0);

        double HalfWidth(double s) =>
            (river.Width.Min + ((river.Width.Max - river.Width.Min)
                * Noise.Fractal1D(s, _settings.RiverWidthScale, 2, _seed, ChannelRiverWidth + (index * 8)))) / 2.0;

        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                var (distSq, s) = line.Nearest(x + 0.5, y + 0.5);
                var offset = amplitude * ((2.0 * Noise.Fractal2D(x, y, _settings.ShoreScale, 2, _seed, ChannelShore + (index * 8))) - 1.0);
                var limit = HalfWidth(s) + offset;
                if (limit > 0 && distSq < limit * limit)
                {
                    _water[x, y] = true;
                }
            }
        }

        foreach (var crossing in river.Crossings)
        {
            var (_, sc) = line.Nearest(crossing.Point.X + 0.5, crossing.Point.Y + 0.5);
            var reach = (river.Width.Max / 2.0) + amplitude + 2.0;
            for (var y = 0; y < _height; y++)
            {
                for (var x = 0; x < _width; x++)
                {
                    var (distSq, s) = line.Nearest(x + 0.5, y + 0.5);
                    if (Math.Abs(s - sc) <= crossing.Width / 2.0 && distSq < reach * reach)
                    {
                        _water[x, y] = false;
                        _forcedSand[x, y] = true;
                    }
                }
            }
        }
    }

    private void BuildLake(LakeConfig lake, ulong index)
    {
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                var dx = x + 0.5 - lake.Center.X;
                var dy = y + 0.5 - lake.Center.Y;
                var length = Math.Sqrt((dx * dx) + (dy * dy));
                var radius = lake.Radius;
                if (length > 1e-9)
                {
                    // Raio pela direção normalizada, sem trigonometria.
                    var n = Noise.Fractal2D(3.0 * dx / length, 3.0 * dy / length, 1.5, 2, _seed, ChannelLake + (index * 8));
                    radius *= 1.0 + (_settings.LakeIrregularity * ((2.0 * n) - 1.0));
                }

                if (length < radius)
                {
                    _water[x, y] = true;
                }
            }
        }
    }

    // --------------------------------------------------------------- platôs

    private void BuildPlateaus()
    {
        var amplitude = _settings.ShoreIrregularity / 2.0;
        for (var i = 0; i < _config.Plateaus.Count; i++)
        {
            var plateau = _config.Plateaus[i];
            var mask = new Mask(_width, _height);
            var channel = ChannelPlateau + ((ulong)i * 8);
            for (var y = 0; y < _height; y++)
            {
                for (var x = 0; x < _width; x++)
                {
                    var offset = amplitude * ((2.0 * Noise.Fractal2D(x, y, _settings.ShoreScale, 2, _seed, channel)) - 1.0);
                    var cx = x + 0.5;
                    var cy = y + 0.5;
                    bool inside;
                    if (plateau.IsRect)
                    {
                        var depth = Math.Min(
                            Math.Min(cx - plateau.RectX, plateau.RectX + plateau.RectWidth - cx),
                            Math.Min(cy - plateau.RectY, plateau.RectY + plateau.RectHeight - cy));
                        inside = depth + offset > 0;
                    }
                    else
                    {
                        var qx = (cx - plateau.Center.X) / plateau.RadiusX;
                        var qy = (cy - plateau.Center.Y) / plateau.RadiusY;
                        var q = Math.Sqrt((qx * qx) + (qy * qy));
                        inside = (q - 1.0) * Math.Min(plateau.RadiusX, plateau.RadiusY) < offset;
                    }

                    mask[x, y] = inside;
                }
            }

            _plateaus.Add(mask);
        }
    }

    // -------------------------------------------------------------- manchas

    private void BuildPatches()
    {
        for (var k = 0; k < _config.Patches.Count; k++)
        {
            var patch = _config.Patches[k];
            var channel = ChannelPatch + ((ulong)k * 8);
            var values = new double[_width * _height];
            for (var y = 0; y < _height; y++)
            {
                for (var x = 0; x < _width; x++)
                {
                    values[(y * _width) + x] = Noise.Fractal2D(x, y, patch.Scale, 3, _seed, channel);
                }
            }

            var threshold = Quantile(values, 1.0 - patch.Coverage);
            var mask = new Mask(_width, _height);
            for (var y = 0; y < _height; y++)
            {
                for (var x = 0; x < _width; x++)
                {
                    mask[x, y] = patch.Coverage > 0 && values[(y * _width) + x] >= threshold;
                }
            }

            _patches.Add(mask);
        }
    }

    // ------------------------------------------------------------- proteção

    private void ApplyProtections()
    {
        var radius = _settings.PointProtection;
        foreach (var point in _config.Points)
        {
            Protect(point.X - radius, point.Y - radius, point.X + radius, point.Y + radius);
        }

        var margin = _settings.ExitProtection;
        foreach (var exit in _config.Exits)
        {
            Protect(exit.X - margin, exit.Y - margin, exit.X + exit.Width - 1 + margin, exit.Y + exit.Height - 1 + margin);
        }
    }

    /// <summary>
    /// Sem água no retângulo; sem borda de platô: se o retângulo (com 1 tile
    /// a mais) não fica todo no topo de um platô, o platô sai dele.
    /// </summary>
    private void Protect(int x0, int y0, int x1, int y1)
    {
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                _water[x, y] = false;
            }
        }

        foreach (var plateau in _plateaus)
        {
            var onTop = true;
            for (var y = y0 - 1; y <= y1 + 1 && onTop; y++)
            {
                for (var x = x0 - 1; x <= x1 + 1 && onTop; x++)
                {
                    onTop = plateau.InOrOutside(x, y);
                }
            }

            if (onTop)
            {
                continue;
            }

            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    plateau[x, y] = false;
                }
            }
        }
    }

    // ------------------------------------------------------------ composição

    private sealed class Composition
    {
        public required Mask Water { get; init; }

        public required Mask Sand { get; init; }

        public required Mask Plateau { get; init; }

        public required List<Mask> PlateauParts { get; init; }

        public required Mask Ring { get; init; }

        public required Mask Ramps { get; init; }

        public required List<PatchResult> Patches { get; init; }

        public required Mask Collision { get; init; }

        public required Mask Blocked { get; init; }
    }

    /// <summary>
    /// Limpa as máscaras na ordem de prioridade e monta a grade combinada. A
    /// limpeza roda depois de tudo que mexe nas máscaras brutas.
    /// </summary>
    private Composition Compose()
    {
        var water = Transitions.Regularize(_water.Clone());

        // Margem de areia: anel em volta da água, só onde o ruído passa do limiar.
        var ring = water.Dilate(_settings.SandRing).Except(water);
        var ringValues = new List<double>();
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                if (ring[x, y])
                {
                    ringValues.Add(Noise.Fractal2D(x, y, _settings.SandScale, 2, _seed, ChannelSand));
                }
            }
        }

        var sandRaw = _forcedSand.Except(water);
        if (ringValues.Count > 0 && _settings.SandCoverage > 0)
        {
            var threshold = Quantile(ringValues.ToArray(), 1.0 - _settings.SandCoverage);
            for (var y = 0; y < _height; y++)
            {
                for (var x = 0; x < _width; x++)
                {
                    if (ring[x, y] && Noise.Fractal2D(x, y, _settings.SandScale, 2, _seed, ChannelSand) >= threshold)
                    {
                        sandRaw[x, y] = true;
                    }
                }
            }
        }

        var sand = Transitions.Regularize(sandRaw);

        // Platôs: abaixo da areia, longe 1 tile dela e da água.
        var plateauRaw = new Mask(_width, _height);
        foreach (var part in _plateaus)
        {
            plateauRaw.UnionWith(part);
        }

        var plateau = Transitions.Regularize(plateauRaw.Except(water.Dilate(1)).Except(sand.Dilate(1)));
        var parts = _plateaus.Select(part => IntersectWith(part, plateau)).ToList();

        // Manchas, na ordem de prioridade, separadas 1 tile das de cima.
        var taken = sand.Clone();
        taken.UnionWith(plateau);
        var patches = new List<PatchResult>();
        for (var k = 0; k < _patches.Count; k++)
        {
            var patch = Transitions.Regularize(_patches[k].Except(water).Except(taken.Dilate(1)));
            taken.UnionWith(patch);
            patches.Add(new PatchResult(_config.Patches[k].Block, patch));
        }

        // Borda dos platôs: célula do platô com algum vizinho (de 8) fora dele.
        var edge = new Mask(_width, _height);
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                if (!plateau[x, y])
                {
                    continue;
                }

                for (var dy = -1; dy <= 1 && !edge[x, y]; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (!plateau.InOrOutside(x + dx, y + dy))
                        {
                            edge[x, y] = true;
                            break;
                        }
                    }
                }
            }
        }

        var rampRaw = _extraRamps.Clone();
        for (var i = 0; i < parts.Count; i++)
        {
            foreach (var ramp in RampsOf(i, parts[i]))
            {
                AddRamp(rampRaw, parts[i], ramp);
            }
        }

        var ramps = Transitions.Regularize(rampRaw.Except(water));
        var collision = edge.Except(ramps);
        var blocked = water.Clone();
        blocked.UnionWith(collision);

        return new Composition
        {
            Water = water,
            Sand = sand,
            Plateau = plateau,
            PlateauParts = parts,
            Ring = edge,
            Ramps = ramps,
            Patches = patches,
            Collision = collision,
            Blocked = blocked,
        };
    }

    private IReadOnlyList<RampConfig> RampsOf(int index, Mask part)
    {
        if (_config.Plateaus[index].Ramps.Count > 0)
        {
            return _config.Plateaus[index].Ramps;
        }

        // Sem lista: duas rampas em lados opostos, escolhidas pela semente.
        var bounds = Bounds(part);
        if (bounds is null)
        {
            return Array.Empty<RampConfig>();
        }

        var (x0, y0, x1, y1) = bounds.Value;
        var random = new SeededRandom(_seed ^ Noise.Mix(ChannelRamp + (ulong)index));
        var vertical = random.NextInt(2) == 0;
        var span = vertical ? x1 - x0 + 1 : y1 - y0 + 1;
        var middle = vertical ? (x0 + x1) / 2 : (y0 + y1) / 2;
        var spread = Math.Max(1, span / 4);
        var first = middle + random.NextInt((2 * spread) + 1) - spread;
        var second = middle + random.NextInt((2 * spread) + 1) - spread;
        return vertical
            ? new[] { new RampConfig("norte", first), new RampConfig("sul", second) }
            : new[] { new RampConfig("oeste", first), new RampConfig("leste", second) };
    }

    /// <summary>
    /// Rampa: retângulo que atravessa a borda do platô no lado pedido, com a
    /// largura de rampa, de 1 tile fora a 2 tiles dentro da borda.
    /// </summary>
    private void AddRamp(Mask ramps, Mask part, RampConfig ramp)
    {
        var bounds = Bounds(part);
        if (bounds is null)
        {
            return;
        }

        var (bx0, by0, bx1, by1) = bounds.Value;
        var horizontalSide = ramp.Side is "norte" or "sul";
        var position = ramp.Position ?? (horizontalSide ? (bx0 + bx1) / 2 : (by0 + by1) / 2);
        var start = position - ((_settings.RampWidth - 1) / 2);
        var low = int.MaxValue;
        var high = int.MinValue;
        for (var k = start; k < start + _settings.RampWidth; k++)
        {
            int? edge = ramp.Side switch
            {
                "norte" => FirstIn(part, k, vertical: true, fromStart: true),
                "sul" => FirstIn(part, k, vertical: true, fromStart: false),
                "oeste" => FirstIn(part, k, vertical: false, fromStart: true),
                _ => FirstIn(part, k, vertical: false, fromStart: false),
            };
            if (edge is { } e)
            {
                low = Math.Min(low, e);
                high = Math.Max(high, e);
            }
        }

        if (low == int.MaxValue)
        {
            return;
        }

        var (from, to) = ramp.Side is "norte" or "oeste" ? (low - 1, high + 2) : (low - 2, high + 1);
        for (var k = start; k < start + _settings.RampWidth; k++)
        {
            for (var d = from; d <= to; d++)
            {
                if (horizontalSide)
                {
                    ramps[k, d] = true;
                }
                else
                {
                    ramps[d, k] = true;
                }
            }
        }
    }

    private static int? FirstIn(Mask mask, int line, bool vertical, bool fromStart)
    {
        var length = vertical ? mask.Height : mask.Width;
        for (var i = 0; i < length; i++)
        {
            var d = fromStart ? i : length - 1 - i;
            if (vertical ? mask[line, d] : mask[d, line])
            {
                return d;
            }
        }

        return null;
    }

    // ---------------------------------------------------------------- alcance

    private IEnumerable<(int X, int Y)> Origin()
    {
        var entry = _config.Points.FirstOrDefault(p => p.Type == "entrada");
        if (entry is not null)
        {
            return new[] { (entry.X, entry.Y) };
        }

        return ExitCells(_config.Exits[0]);
    }

    private static List<(int X, int Y)> ExitCells(ExitConfig exit)
    {
        var cells = new List<(int X, int Y)>();
        for (var y = exit.Y; y < exit.Y + exit.Height; y++)
        {
            for (var x = exit.X; x < exit.X + exit.Width; x++)
            {
                cells.Add((x, y));
            }
        }

        return cells;
    }

    /// <summary>
    /// Os alvos do alcance: um tile de cada saída, o tile de cada ponto e o
    /// topo de cada platô. Devolve o primeiro inalcançável, ou <c>null</c>.
    /// </summary>
    private (string? Label, IReadOnlyList<(int X, int Y)> Cells) FirstUnreachable(Composition composition)
    {
        var reached = Reachability.Flood(composition.Blocked, Origin());
        foreach (var exit in _config.Exits)
        {
            var cells = ExitCells(exit);
            if (!cells.Exists(c => reached[c.X, c.Y]))
            {
                return ($"A saída '{exit.Name}' ({exit.X}, {exit.Y}, {exit.Width}×{exit.Height})", cells);
            }
        }

        foreach (var point in _config.Points)
        {
            if (!reached[point.X, point.Y])
            {
                return ($"O ponto '{point.Name}' no tile ({point.X}, {point.Y})", new[] { (point.X, point.Y) });
            }
        }

        for (var i = 0; i < composition.PlateauParts.Count; i++)
        {
            if (TopCell(composition.PlateauParts[i], composition.Ring) is { } top && !reached[top.X, top.Y])
            {
                return ($"O topo do platô platos[{i}] no tile ({top.X}, {top.Y})", new[] { top });
            }
        }

        return (null, Array.Empty<(int, int)>());
    }

    /// <summary>Célula do topo (platô fora da borda) mais perto do centro do platô.</summary>
    public static (int X, int Y)? TopCell(Mask part, Mask ring)
    {
        long sumX = 0;
        long sumY = 0;
        var count = 0;
        for (var y = 0; y < part.Height; y++)
        {
            for (var x = 0; x < part.Width; x++)
            {
                if (part[x, y])
                {
                    sumX += x;
                    sumY += y;
                    count++;
                }
            }
        }

        if (count == 0)
        {
            return null;
        }

        var cx = sumX / (double)count;
        var cy = sumY / (double)count;
        (int X, int Y)? best = null;
        var bestDistance = double.MaxValue;
        for (var y = 0; y < part.Height; y++)
        {
            for (var x = 0; x < part.Width; x++)
            {
                if (!part[x, y] || ring[x, y])
                {
                    continue;
                }

                var d = ((x - cx) * (x - cx)) + ((y - cy) * (y - cy));
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = (x, y);
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Alarga as células bloqueadas do caminho para a largura de passagem:
    /// água vira areia e borda de platô vira rampa.
    /// </summary>
    private void OpenPassage(Composition composition, IReadOnlyList<(int X, int Y)> path)
    {
        var low = -((_settings.PassageWidth - 1) / 2);
        var high = _settings.PassageWidth / 2;
        foreach (var (x, y) in path)
        {
            if (!composition.Blocked[x, y])
            {
                continue;
            }

            var isWater = composition.Water[x, y];
            for (var dy = low; dy <= high; dy++)
            {
                for (var dx = low; dx <= high; dx++)
                {
                    var bx = x + dx;
                    var by = y + dy;
                    if (!_water.Inside(bx, by))
                    {
                        continue;
                    }

                    if (isWater)
                    {
                        _water[bx, by] = false;
                        _forcedSand[bx, by] = true;
                    }
                    else
                    {
                        _water[bx, by] = false;
                        _extraRamps[bx, by] = true;
                    }
                }
            }
        }
    }

    // ---------------------------------------------------------------- pintura

    private GeneratedZone Paint(Composition c, int passages)
    {
        var size = _width * _height;
        var ground = new uint[size];
        var ground2 = new uint[size];
        var decoration = new uint[size];
        var collision = new uint[size];

        // Grama base: três tiles por ruído de baixa frequência, em terços.
        var grass = _blocks.GrassBase;
        var values = new double[size];
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                values[(y * _width) + x] = Noise.Fractal2D(x, y, _settings.GrassScale, 2, _seed, ChannelGrass);
            }
        }

        var cuts = new double[grass.Count - 1];
        for (var i = 0; i < cuts.Length; i++)
        {
            cuts[i] = Quantile(values, (i + 1) / (double)grass.Count);
        }

        for (var i = 0; i < size; i++)
        {
            var band = 0;
            while (band < cuts.Length && values[i] >= cuts[band])
            {
                band++;
            }

            ground[i] = (uint)grass[band] + 1;
        }

        Transitions.Paint(c.Water, _blocks.Find(_settings.WaterBlock)!, ground, _seed, ChannelPaint);
        Transitions.Paint(c.Sand, _blocks.Find(_settings.SandBlock)!, ground2, _seed, ChannelPaint + 1);
        Transitions.Paint(c.Plateau, _blocks.Find(_settings.PlateauBlock)!, ground2, _seed, ChannelPaint + 2);
        for (var k = 0; k < c.Patches.Count; k++)
        {
            Transitions.Paint(c.Patches[k].Mask, _blocks.Find(c.Patches[k].Block)!, ground2, _seed, ChannelPaint + 3 + (ulong)k);
        }

        Transitions.Paint(c.Ramps, _blocks.Find(_settings.RampBlock)!, decoration, _seed, ChannelPaint + 64);

        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                if (c.Collision[x, y])
                {
                    collision[(y * _width) + x] = (uint)_settings.CollisionTile + 1;
                }
            }
        }

        return new GeneratedZone
        {
            Config = _config,
            Ground = ground,
            Ground2 = ground2,
            Decoration = decoration,
            Collision = collision,
            Water = c.Water,
            Sand = c.Sand,
            Plateau = c.Plateau,
            PlateauRing = c.Ring,
            Ramps = c.Ramps,
            Patches = c.Patches,
            Blocked = c.Blocked,
            PassagesOpened = passages,
        };
    }

    // ---------------------------------------------------------------- apoio

    private static Mask IntersectWith(Mask a, Mask b)
    {
        var result = new Mask(a.Width, a.Height);
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
            {
                result[x, y] = a[x, y] && b[x, y];
            }
        }

        return result;
    }

    private static (int X0, int Y0, int X1, int Y1)? Bounds(Mask mask)
    {
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        for (var y = 0; y < mask.Height; y++)
        {
            for (var x = 0; x < mask.Width; x++)
            {
                if (mask[x, y])
                {
                    x0 = Math.Min(x0, x);
                    y0 = Math.Min(y0, y);
                    x1 = Math.Max(x1, x);
                    y1 = Math.Max(y1, y);
                }
            }
        }

        return x0 == int.MaxValue ? null : (x0, y0, x1, y1);
    }

    /// <summary>Valor no quantil <paramref name="q"/> (0 a 1) dos valores, por ordenação.</summary>
    private static double Quantile(double[] values, double q)
    {
        var sorted = (double[])values.Clone();
        Array.Sort(sorted);
        var index = (int)Math.Floor(q * sorted.Length);
        index = Math.Clamp(index, 0, sorted.Length - 1);
        return sorted[index];
    }

    /// <summary>Linha poligonal do rio, com a distância e a posição ao longo dela.</summary>
    private sealed class Polyline
    {
        private readonly IReadOnlyList<Vec> _points;
        private readonly double[] _start;

        public Polyline(IReadOnlyList<Vec> points)
        {
            _points = points;
            _start = new double[points.Count];
            for (var i = 1; i < points.Count; i++)
            {
                var dx = points[i].X - points[i - 1].X;
                var dy = points[i].Y - points[i - 1].Y;
                _start[i] = _start[i - 1] + Math.Sqrt((dx * dx) + (dy * dy));
            }
        }

        /// <summary>Quadrado da distância até a linha e posição (comprimento ao longo dela) do ponto mais perto.</summary>
        public (double DistSq, double S) Nearest(double px, double py)
        {
            var best = double.MaxValue;
            var bestS = 0.0;
            for (var i = 1; i < _points.Count; i++)
            {
                var ax = _points[i - 1].X;
                var ay = _points[i - 1].Y;
                var dx = _points[i].X - ax;
                var dy = _points[i].Y - ay;
                var lengthSq = (dx * dx) + (dy * dy);
                var t = lengthSq <= 0 ? 0 : (((px - ax) * dx) + ((py - ay) * dy)) / lengthSq;
                t = Math.Clamp(t, 0.0, 1.0);
                var qx = ax + (t * dx) - px;
                var qy = ay + (t * dy) - py;
                var distSq = (qx * qx) + (qy * qy);
                if (distSq < best)
                {
                    best = distSq;
                    bestS = _start[i - 1] + (t * (_start[i] - _start[i - 1]));
                }
            }

            return (best, bestS);
        }
    }
}
