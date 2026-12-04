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

    /// <summary>A lista dos tilesets do gerador, com os <c>firstgid</c> usados nas camadas.</summary>
    public required GeneratorTilesets TilesetList { get; init; }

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

    /// <summary>GIDs da camada <c>colisao</c> (borda dos platôs e a colisão copiada dos carimbos).</summary>
    public required uint[] Collision { get; init; }

    /// <summary>GIDs da camada <c>objetos</c> (firstgid dos três tilesets).</summary>
    public required uint[] Objects { get; init; }

    /// <summary>GIDs da camada <c>acima</c>.</summary>
    public required uint[] Above { get; init; }

    /// <summary>Traçados dos caminhos, cada um do alvo até a rede.</summary>
    public required IReadOnlyList<IReadOnlyList<(int X, int Y)>> PathLines { get; init; }

    /// <summary>Faixa andável dos caminhos (sem água nem borda de platô).</summary>
    public required Mask PathMask { get; init; }

    /// <summary>Retângulos das pontes coladas.</summary>
    public required Mask BridgeMask { get; init; }

    /// <summary>Células abertas como vau de areia nos cruzamentos sem ponte.</summary>
    public required Mask FordMask { get; init; }

    /// <summary>Áreas reservadas dos carimbos (retângulo mais 1 tile) e das pontes.</summary>
    public required Mask Reserved { get; init; }

    /// <summary>Carimbos colados (inclusive pontes): nome, canto e tamanho.</summary>
    public required IReadOnlyList<(string Name, int X, int Y, int Width, int Height)> StampAreas { get; init; }

    /// <summary>Floresta: faixa da borda e áreas <c>florestas</c>.</summary>
    public required Mask Forest { get; init; }

    /// <summary>Clareiras da zona.</summary>
    public required Mask Clearings { get; init; }

    /// <summary>Anel em volta das clareiras onde a vegetação usa a lista da floresta (#225).</summary>
    public required Mask ClearingBorder { get; init; }

    /// <summary>Objetos colocados pelo gerador (composição e vegetação), sem os carimbos.</summary>
    public required IReadOnlyList<PlacedObject> PlacedObjects { get; init; }

    /// <summary>Objetos da composição junto aos carimbos que ficaram no mapa (#225).</summary>
    public required IReadOnlyList<PlacedObject> ComposedObjects { get; init; }

    /// <summary>Células das manchas de grama florida do acabamento, no <c>chao_2</c> (#225).</summary>
    public required Mask FlowerPatches { get; init; }

    /// <summary>Células com detalhe de chão na <c>decoracao</c> (#225).</summary>
    public required Mask Details { get; init; }

    /// <summary>Configuração <c>acabamento</c> usada (da zona ou do <c>terreno.json</c>).</summary>
    public required FinishingSettings Finishing { get; init; }

    /// <summary>Lado da janela de densidade mínima.</summary>
    public required int DensityWindow { get; init; }

    /// <summary>Avisos para a saída padrão (por exemplo, vau no lugar de ponte).</summary>
    public required IReadOnlyList<string> Warnings { get; init; }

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

    /// <summary>
    /// Grade do terreno: água (tiles <c>colide</c>) e borda dos platôs, sem
    /// carimbos nem objetos (a grade final é a do <see cref="Valdren.Shared.World.ZoneCollision"/>).
    /// </summary>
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
    private const ulong ChannelDensity = 0xD00;
    private const int MaxPassageRounds = 40;
    private const int MaxDensityRounds = 5;
    private const int CorrectionSize = 3;

    private readonly TerrainSettings _settings;
    private readonly TerrainBlocks _blocks;
    private readonly ZoneConfig _config;
    private readonly WorldObjectCatalog _catalog;
    private readonly IReadOnlyList<Valdren.Shared.World.ZoneTileset> _tilesets;
    private readonly GeneratorTilesets _tilesetList;
    private readonly IReadOnlyDictionary<string, Stamp> _stamps;
    private readonly ulong _seed;
    private readonly int _width;
    private readonly int _height;

    // Máscaras brutas, antes da limpeza; as passagens mexem nelas.
    private readonly Mask _water;
    private readonly Mask _forcedSand;
    private readonly List<Mask> _plateaus = new();
    private readonly Mask _extraRamps;
    private readonly List<Mask> _patches = new();

    // Carimbos, pontes e caminhos.
    private readonly Mask _reserved;

    // Parte da reserva que tira a água: a dos carimbos sem 'sobreAgua' e a
    // das pontes. Sem carimbo 'sobreAgua', é igual a _reserved.
    private readonly Mask _dryReserved;

    // Reserva (retângulo mais 1 tile) dos carimbos com 'sobreAgua': a água
    // fica, e a passagem do alcance não abre areia ali.
    private readonly Mask _overWaterReserved;

    // Reserva (retângulo mais 1 tile) dos carimbos com 'sobrePlato': o platô
    // fica, sem borda em volta do carimbo. Sem carimbo 'sobrePlato', é vazia.
    private readonly Mask _onPlateauReserved;
    private readonly Mask _bridgeMask;
    private readonly Mask _fordMask;
    private readonly List<(Stamp Stamp, int X, int Y, bool OverWater)> _pasted = new();
    private readonly FinishingSettings _finishingSettings;
    private Mask _details;
    private readonly List<string> _warnings = new();
    private Mask? _pathBand;

    private TerrainGenerator(ZoneGenInputs inputs)
    {
        _settings = inputs.Terrain;
        _blocks = inputs.Blocks;
        _config = inputs.Zone;
        _catalog = inputs.Objects;
        _tilesets = inputs.Tilesets;
        _tilesetList = inputs.TilesetList;
        _stamps = inputs.Stamps;
        _seed = unchecked((ulong)(long)_config.Seed);
        _width = _config.Width;
        _height = _config.Height;
        _water = new Mask(_width, _height);
        _forcedSand = new Mask(_width, _height);
        _extraRamps = new Mask(_width, _height);
        _reserved = new Mask(_width, _height);
        _dryReserved = new Mask(_width, _height);
        _overWaterReserved = new Mask(_width, _height);
        _onPlateauReserved = new Mask(_width, _height);
        _bridgeMask = new Mask(_width, _height);
        _fordMask = new Mask(_width, _height);
        _finishingSettings = _config.Finishing ?? _settings.Finishing;
        _details = new Mask(_width, _height);
    }

    /// <summary>Gera a zona.</summary>
    /// <exception cref="GenerationException">Algum alvo continua inalcançável ou a densidade mínima não fecha.</exception>
    public static GeneratedZone Generate(ZoneGenInputs inputs) => new TerrainGenerator(inputs).Run();

    private GeneratedZone Run()
    {
        // Reserva dos carimbos antes de água, platôs e manchas. Com
        // 'sobreAgua', a reserva vale para tudo menos a água; com 'sobrePlato',
        // para tudo menos o platô.
        foreach (var placement in _config.Stamps)
        {
            var stamp = _stamps[placement.File];
            _pasted.Add((stamp, placement.X, placement.Y, placement.OverWater));
            for (var y = placement.Y - 1; y <= placement.Y + stamp.Height; y++)
            {
                for (var x = placement.X - 1; x <= placement.X + stamp.Width; x++)
                {
                    _reserved[x, y] = true;
                    if (placement.OnPlateau)
                    {
                        _onPlateauReserved[x, y] = true;
                    }

                    if (placement.OverWater)
                    {
                        _overWaterReserved[x, y] = true;
                    }
                    else
                    {
                        _dryReserved[x, y] = true;
                    }
                }
            }
        }

        BuildWater();
        BuildPlateaus();
        BuildPatches();
        ApplyProtections();

        var passages = 0;
        var composition = Settle(ref passages);

        // Caminhos e cruzamentos de água.
        var targets = Paths.Targets(_config, _reserved);
        var plan = Paths.Trace(_config, _settings.Path, _seed, composition.Water, composition.Collision, _reserved, targets);
        ResolveCrossings(plan, composition.Water);
        composition = Compose();
        var bandForbidden = composition.Collision.Clone();
        bandForbidden.UnionWith(_reserved);
        _pathBand = Paths.Band(plan, composition.Water, bandForbidden);

        // Limpeza com o caminho e escolha dos tiles.
        composition = Settle(ref passages);
        var layers = Paint(composition);

        // Carimbos (inclusive pontes) e transição dos pisos deles (#225).
        PasteStamps(layers);
        var finishing = new Finishing(_width, _height, _finishingSettings, _blocks, _settings.WaterBlock, _tilesetList, _tilesets, _seed);
        var stampAreas = _pasted.Select(p => new StampArea(p.Stamp.Name, p.X, p.Y, p.Stamp.Width, p.Stamp.Height, p.OverWater)).ToList();
        finishing.StampFloors(layers, stampAreas);

        // Água final (a do terreno e a dos carimbos) e a faixa colada nela.
        var water = composition.Water.Clone();
        water.UnionWith(finishing.WaterMask(layers.Ground));
        var nearWater = water.Dilate(1);
        var protectedArea = ProtectedArea();

        // Composição, vegetação (com a borda de clareira), retirada e densidade.
        var pathMask = _pathBand.Except(composition.Water).Except(composition.Collision);
        var forest = Vegetation.ForestMask(_config);
        var clearings = Vegetation.ClearingMask(_config);
        var clearingBorder = Vegetation.ClearingBorderMask(clearings, _finishingSettings.ClearingBorder.Width);
        var placer = new ObjectPlacer(_width, _height, layers.Objects, layers.Above, VegetationForbidden(composition, clearings, nearWater));
        var composed = finishing.Compose(placer, _catalog, stampAreas);
        Vegetation.Place(placer, _config, _catalog, forest, _seed, clearingBorder, _finishingSettings.ClearingBorder.Density);

        // Manchas de grama florida, longe da água, do caminho, das saídas,
        // dos pontos e da reserva dos carimbos.
        var flowerForbidden = nearWater.Clone();
        flowerForbidden.UnionWith(_pathBand!);
        flowerForbidden.UnionWith(protectedArea);
        flowerForbidden.UnionWith(_reserved);
        var flowers = finishing.FlowerPatches(layers, flowerForbidden);

        for (var round = 0; round < MaxDensityRounds; round++)
        {
            RemoveBlockingObjects(composition, layers, placer);
            if (!FixDensity(layers, placer, clearings))
            {
                break;
            }
        }

        RemoveBlockingObjects(composition, layers, placer);

        // Detalhes de chão, longe da água, das saídas e dos pontos, fora do
        // caminho e da reserva dos carimbos (nada gerado entra nela).
        var detailForbidden = nearWater.Clone();
        detailForbidden.UnionWith(protectedArea);
        detailForbidden.UnionWith(_pathBand!);
        detailForbidden.UnionWith(_reserved);
        _details = finishing.Details(layers, detailForbidden, pathMask);

        // A retirada final pode reabrir janelas só de grama lisa. Aqui só a
        // mancha de correção entra, porque ela fica no chao_2 e não bloqueia
        // o alcance; se não couber, a geração falha citando a janela.
        FixDensity(layers, placer, clearings, allowObjects: false);

        return new GeneratedZone
        {
            Config = _config,
            TilesetList = _tilesetList,
            Ground = layers.Ground,
            Ground2 = layers.Ground2,
            Decoration = layers.Decoration,
            Collision = layers.Collision,
            Objects = layers.Objects,
            Above = layers.Above,
            Water = composition.Water,
            Sand = composition.Sand,
            Plateau = composition.Plateau,
            PlateauRing = composition.Ring,
            Ramps = composition.Ramps,
            Patches = composition.Patches,
            Blocked = composition.Blocked,
            PassagesOpened = passages,
            PathLines = plan.Lines,
            PathMask = pathMask,
            BridgeMask = _bridgeMask,
            FordMask = _fordMask,
            Reserved = _reserved,
            StampAreas = _pasted.Select(p => (p.Stamp.Name, p.X, p.Y, p.Stamp.Width, p.Stamp.Height)).ToList(),
            Forest = forest,
            Clearings = clearings,
            ClearingBorder = clearingBorder,
            PlacedObjects = placer.Placed(),
            ComposedObjects = composed.Where(placer.IsAlive).Select(placer.At).ToList(),
            FlowerPatches = flowers,
            Details = _details,
            Finishing = _finishingSettings,
            DensityWindow = _settings.Density.Window,
            Warnings = _warnings,
        };
    }

    /// <summary>
    /// Limpa as máscaras e abre passagens até todos os alvos ficarem
    /// alcançáveis (parte 1).
    /// </summary>
    private Composition Settle(ref int passages)
    {
        while (true)
        {
            var composition = Compose();
            var (label, cells) = FirstUnreachable(composition.Blocked, composition.PlateauParts, composition.Ring);
            if (label is null)
            {
                return composition;
            }

            if (passages >= MaxPassageRounds)
            {
                throw new GenerationException($"{label} continua inalcançável depois de abrir {passages} passagens.");
            }

            var reached = Reachability.Flood(composition.Blocked, Origin());

            // A passagem não abre areia na reserva dos carimbos 'sobreAgua'.
            var impassable = IntersectWith(composition.Blocked, _overWaterReserved);
            var path = Reachability.CheapestPath(composition.Blocked, reached, cells, impassable);
            if (path.Count == 0)
            {
                if (Reachability.CheapestPath(composition.Blocked, reached, cells).Count > 0)
                {
                    throw new GenerationException($"{label} é inalcançável e o único caminho passa pela água reservada {OverWaterStampNames()}, onde a passagem não abre areia.");
                }

                throw new GenerationException($"{label} é inalcançável e não há caminho dentro do mapa até esse alvo.");
            }

            OpenPassage(composition, path);
            passages++;
        }
    }

    /// <summary>Nomes dos carimbos com <c>sobreAgua</c>, para as mensagens.</summary>
    private string OverWaterStampNames()
    {
        var names = new List<string>();
        for (var i = 0; i < _config.Stamps.Count; i++)
        {
            if (_config.Stamps[i].OverWater)
            {
                names.Add($"do carimbo '{_config.Stamps[i].File}' (carimbos[{i}])");
            }
        }

        return string.Join(" ou ", names);
    }

    // ------------------------------------------------------------ cruzamentos

    /// <summary>
    /// Cada trecho do traçado sobre água vira ponte (o primeiro carimbo de
    /// <c>pontes</c> com a orientação certa e vão suficiente, se couber) ou
    /// vau de areia, com aviso.
    /// </summary>
    private void ResolveCrossings(PathPlan plan, Mask water)
    {
        foreach (var run in Paths.Runs(plan, water))
        {
            var line = plan.Lines[run.Line];
            var cells = new List<(int X, int Y)>();
            for (var j = run.Start; j <= run.End; j++)
            {
                cells.Add(line[j]);
            }

            if (cells.TrueForAll(c => _bridgeMask[c.X, c.Y]))
            {
                continue;
            }

            var minX = cells.Min(c => c.X);
            var maxX = cells.Max(c => c.X);
            var minY = cells.Min(c => c.Y);
            var maxY = cells.Max(c => c.Y);
            var horizontal = maxX - minX >= maxY - minY;
            var length = (horizontal ? maxX - minX : maxY - minY) + 1;
            var orientation = horizontal ? "horizontal" : "vertical";
            var bridge = _config.Bridges.FirstOrDefault(b => b.Orientation == orientation && b.Span >= length);
            if (bridge is not null)
            {
                var stamp = _stamps[bridge.File];
                var sx = ((minX + maxX) / 2) - ((stamp.Width - 1) / 2);
                var sy = ((minY + maxY) / 2) - ((stamp.Height - 1) / 2);
                if (BridgeFits(stamp, sx, sy, cells))
                {
                    _pasted.Add((stamp, sx, sy, false));
                    for (var y = sy; y < sy + stamp.Height; y++)
                    {
                        for (var x = sx; x < sx + stamp.Width; x++)
                        {
                            _water[x, y] = false;
                            _forcedSand[x, y] = false;
                            _reserved[x, y] = true;
                            _dryReserved[x, y] = true;
                            _bridgeMask[x, y] = true;
                        }
                    }

                    continue;
                }
            }

            for (var j = run.Start; j <= run.End; j++)
            {
                var (x, y) = line[j];
                var w = plan.Widths[run.Line][j];
                var low = -((w - 1) / 2);
                for (var dy = low; dy < low + w; dy++)
                {
                    for (var dx = low; dx < low + w; dx++)
                    {
                        if (_water.Inside(x + dx, y + dy) && !_reserved[x + dx, y + dy])
                        {
                            _water[x + dx, y + dy] = false;
                            _forcedSand[x + dx, y + dy] = true;
                            _fordMask[x + dx, y + dy] = true;
                        }
                    }
                }
            }

            var middle = cells[cells.Count / 2];
            _warnings.Add($"Aviso: cruzamento de água em ({middle.X}, {middle.Y}) sem carimbo de ponte que sirva; aberto um vau de areia.");
        }
    }

    private bool BridgeFits(Stamp stamp, int sx, int sy, List<(int X, int Y)> cells)
    {
        if (sx < 0 || sy < 0 || sx + stamp.Width > _width || sy + stamp.Height > _height)
        {
            return false;
        }

        if (!cells.TrueForAll(c => c.X >= sx && c.X < sx + stamp.Width && c.Y >= sy && c.Y < sy + stamp.Height))
        {
            return false;
        }

        if (_config.Points.Any(p => p.X >= sx && p.X < sx + stamp.Width && p.Y >= sy && p.Y < sy + stamp.Height))
        {
            return false;
        }

        if (_config.Exits.Any(e => ZoneGenConfig.Overlaps(sx, sy, stamp.Width, stamp.Height, e.X, e.Y, e.Width, e.Height)))
        {
            return false;
        }

        return !_pasted.Exists(p => ZoneGenConfig.Overlaps(sx, sy, stamp.Width, stamp.Height, p.X, p.Y, p.Stamp.Width, p.Stamp.Height));
    }

    // -------------------------------------------------------------- carimbos

    /// <summary>
    /// Cola os carimbos: cada célula não vazia de cada camada do carimbo
    /// substitui a célula da zona na mesma camada, inclusive a <c>colisao</c>.
    /// </summary>
    private void PasteStamps(MapLayers layers)
    {
        foreach (var (stamp, sx, sy, _) in _pasted)
        {
            foreach (var name in Stamp.LayerNames)
            {
                var target = name switch
                {
                    "chao" => layers.Ground,
                    "chao_2" => layers.Ground2,
                    "decoracao" => layers.Decoration,
                    "objetos" => layers.Objects,
                    "acima" => layers.Above,
                    _ => layers.Collision,
                };
                for (var y = 0; y < stamp.Height; y++)
                {
                    for (var x = 0; x < stamp.Width; x++)
                    {
                        var gid = stamp.Get(name, x, y);
                        if (gid != 0)
                        {
                            target[((sy + y) * _width) + sx + x] = gid;
                        }
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------- vegetação

    /// <summary>
    /// Onde nenhuma célula de objeto entra: caminho, ponte, vau, água e a
    /// faixa de 1 tile colada nela (<paramref name="nearWater"/>), borda de
    /// platô, rampa, proteção dos pontos e das saídas, área reservada de
    /// carimbo e clareiras.
    /// </summary>
    private Mask VegetationForbidden(Composition c, Mask clearings, Mask nearWater)
    {
        var forbidden = _pathBand!.Clone();
        forbidden.UnionWith(_bridgeMask);
        forbidden.UnionWith(_fordMask);
        forbidden.UnionWith(c.Water);
        forbidden.UnionWith(nearWater);
        forbidden.UnionWith(c.Ring);
        forbidden.UnionWith(c.Ramps);
        forbidden.UnionWith(_reserved);
        forbidden.UnionWith(clearings);
        forbidden.UnionWith(ProtectedArea());
        return forbidden;
    }

    /// <summary>Proteção dos pontos (raio) e das saídas (margem).</summary>
    private Mask ProtectedArea()
    {
        var forbidden = new Mask(_width, _height);
        var radius = _settings.PointProtection;
        foreach (var point in _config.Points)
        {
            MarkRect(forbidden, point.X - radius, point.Y - radius, point.X + radius, point.Y + radius);
        }

        var margin = _settings.ExitProtection;
        foreach (var exit in _config.Exits)
        {
            MarkRect(forbidden, exit.X - margin, exit.Y - margin, exit.X + exit.Width - 1 + margin, exit.Y + exit.Height - 1 + margin);
        }

        return forbidden;
    }

    private static void MarkRect(Mask mask, int x0, int y0, int x1, int y1)
    {
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                mask[x, y] = true;
            }
        }
    }

    /// <summary>
    /// Alcance com as bases dos objetos bloqueando: enquanto um alvo ficar
    /// inalcançável, acha o caminho com menos células bloqueadas passando só
    /// por bases de objeto e retira os objetos dessas bases.
    /// </summary>
    private void RemoveBlockingObjects(Composition composition, MapLayers layers, ObjectPlacer placer)
    {
        for (var round = 0; ; round++)
        {
            var blocked = GeneratedTilesets.Blocked(
                _width, _height, _tilesetList, _tilesets, layers.Collision, layers.Ground, layers.Ground2, layers.Decoration, layers.Objects, layers.Above);
            var (label, cells) = FirstUnreachable(blocked, composition.PlateauParts, composition.Ring);
            if (label is null)
            {
                return;
            }

            if (round >= MaxPassageRounds)
            {
                throw new GenerationException($"{label} continua inalcançável depois de retirar objetos {round} vezes.");
            }

            var reached = Reachability.Flood(blocked, Origin());
            var impassable = blocked.Except(placer.BaseMask());
            var path = Reachability.CheapestPath(blocked, reached, cells, impassable);
            var removed = false;
            foreach (var (x, y) in path)
            {
                var owner = placer.BaseOwnerAt(x, y);
                if (owner >= 0)
                {
                    placer.Remove(owner);
                    removed = true;
                }
            }

            if (!removed)
            {
                throw new GenerationException($"{label} ficou inalcançável depois de colar os carimbos e os objetos, e retirar objetos não resolve.");
            }
        }
    }

    // ------------------------------------------------------------- densidade

    /// <summary>
    /// Para cada janela só de grama lisa, em ordem de linha: um objeto do
    /// campo na primeira posição válida escolhida por hash; senão, uma mancha
    /// 3×3 do bloco de correção; senão, erro. Devolve se mudou algo. Com
    /// <paramref name="allowObjects"/> falso, só a mancha entra (conferência
    /// final, depois da última retirada de objetos).
    /// </summary>
    private bool FixDensity(MapLayers layers, ObjectPlacer placer, Mask clearings, bool allowObjects = true)
    {
        var window = _settings.Density.Window;
        var changed = false;
        while (true)
        {
            var failing = Density.FailingWindows(
                _width, _height, window, layers.Ground, layers.Ground2, layers.Decoration, layers.Objects, layers.Above, _blocks.GrassBase, clearings);
            if (failing.Count == 0)
            {
                return changed;
            }

            var (wx, wy) = failing[0];
            if (!allowObjects)
            {
                if (!DensityPatch(layers, wx, wy, window))
                {
                    throw new GenerationException($"a janela de {window}×{window} em ({wx}, {wy}) ficou só grama lisa depois de retirar objetos para o alcance, e não cabe nela mancha de correção.");
                }
            }
            else if (!DensityObject(placer, wx, wy, window) && !DensityPatch(layers, wx, wy, window))
            {
                throw new GenerationException($"a janela de {window}×{window} em ({wx}, {wy}) é só grama lisa e não cabe nela nem objeto de 'objetosCampo' nem mancha de correção.");
            }

            changed = true;
        }
    }

    private bool DensityObject(ObjectPlacer placer, int wx, int wy, int window)
    {
        var list = _config.Vegetation.FieldObjects;
        if (list.Count == 0)
        {
            return false;
        }

        var hash = Noise.Hash(wx, wy, _seed, ChannelDensity);
        var cells = window * window;
        var start = (int)(hash % (ulong)cells);
        var first = (int)((hash >> 32) % (ulong)list.Count);
        for (var k = 0; k < cells; k++)
        {
            var index = (start + k) % cells;
            var ax = wx + (index % window);
            var ay = wy + (index / window);
            for (var m = 0; m < list.Count; m++)
            {
                if (placer.TryPlace(_catalog.Find(list[(first + m) % list.Count].Name)!, ax, ay))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool DensityPatch(MapLayers layers, int wx, int wy, int window)
    {
        var span = window - CorrectionSize + 1;
        var positions = span * span;
        var start = (int)(Noise.Hash(wx, wy, _seed, ChannelDensity + 1) % (ulong)positions);
        for (var k = 0; k < positions; k++)
        {
            var index = (start + k) % positions;
            var px = wx + (index % span);
            var py = wy + (index / span);

            // Separação de 1 tile dos outros terrenos do chao_2.
            var free = true;
            for (var y = py - 1; y <= py + CorrectionSize && free; y++)
            {
                for (var x = px - 1; x <= px + CorrectionSize && free; x++)
                {
                    if (x >= 0 && y >= 0 && x < _width && y < _height)
                    {
                        free = layers.Ground2[(y * _width) + x] == 0 && !_reserved[x, y];
                    }
                }
            }

            if (!free)
            {
                continue;
            }

            var mask = new Mask(_width, _height);
            MarkRect(mask, px, py, px + CorrectionSize - 1, py + CorrectionSize - 1);
            Transitions.Paint(mask, _blocks.Find(_settings.Density.CorrectionBlock)!, layers.Ground2, _seed, ChannelPaint + 128);

            // Detalhe de chão não fica sobre o chao_2.
            for (var y = py; y < py + CorrectionSize; y++)
            {
                for (var x = px; x < px + CorrectionSize; x++)
                {
                    if (_details[x, y])
                    {
                        _details[x, y] = false;
                        layers.Decoration[(y * _width) + x] = 0;
                    }
                }
            }

            return true;
        }

        return false;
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
        var water = Transitions.Regularize(_water.Except(_dryReserved));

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

        var sand = Transitions.Regularize(sandRaw.Except(_reserved));

        // Platôs: abaixo da areia, longe 1 tile dela e da água.
        var plateauRaw = new Mask(_width, _height);
        foreach (var part in _plateaus)
        {
            plateauRaw.UnionWith(part);
        }

        // A reserva dos carimbos 'sobrePlato' não tira o platô.
        var plateau = Transitions.Regularize(plateauRaw.Except(water.Dilate(1)).Except(sand.Dilate(1)).Except(_reserved.Except(_onPlateauReserved)));
        var parts = _plateaus.Select(part => IntersectWith(part, plateau)).ToList();

        // Manchas, na ordem de prioridade, separadas 1 tile das de cima. O
        // caminho entra no bloco dele, antes das outras manchas.
        var taken = sand.Clone();
        taken.UnionWith(plateau);
        var patches = new List<PatchResult>();
        var pathPatch = -1;
        if (_pathBand is not null)
        {
            var pathRaw = _pathBand.Except(water).Except(_reserved);
            pathPatch = _config.Patches.ToList().FindIndex(p => p.Block == _settings.Path.Block);
            if (pathPatch >= 0)
            {
                pathRaw.UnionWith(_patches[pathPatch].Except(water).Except(_reserved));
            }

            var path = Transitions.Regularize(pathRaw.Except(taken.Dilate(1)));
            taken.UnionWith(path);
            patches.Add(new PatchResult(_settings.Path.Block, path));
        }

        for (var k = 0; k < _patches.Count; k++)
        {
            if (k == pathPatch)
            {
                continue;
            }

            var patch = Transitions.Regularize(_patches[k].Except(water).Except(_reserved).Except(taken.Dilate(1)));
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

        CheckOnPlateauStamps(plateau, edge);

        var rampRaw = _extraRamps.Clone();
        for (var i = 0; i < parts.Count; i++)
        {
            foreach (var ramp in RampsOf(i, parts[i]))
            {
                AddRamp(rampRaw, parts[i], ramp);
            }
        }

        var ramps = Transitions.Regularize(rampRaw.Except(water).Except(_reserved));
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

    /// <summary>
    /// Cada carimbo com <c>sobrePlato</c> precisa ficar inteiro (retângulo
    /// mais 1 tile) no topo de um platô, sem célula fora dele nem na borda.
    /// </summary>
    private void CheckOnPlateauStamps(Mask plateau, Mask edge)
    {
        foreach (var placement in _config.Stamps)
        {
            if (!placement.OnPlateau)
            {
                continue;
            }

            var stamp = _stamps[placement.File];
            for (var y = placement.Y - 1; y <= placement.Y + stamp.Height; y++)
            {
                for (var x = placement.X - 1; x <= placement.X + stamp.Width; x++)
                {
                    if (!plateau.Inside(x, y) || !plateau[x, y] || edge[x, y])
                    {
                        throw new GenerationException($"o carimbo '{placement.File}' com sobrePlato precisa ficar inteiro no topo de um platô, longe da borda; o tile ({x}, {y}) não é topo de platô.");
                    }
                }
            }
        }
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
    private (string? Label, IReadOnlyList<(int X, int Y)> Cells) FirstUnreachable(Mask blocked, List<Mask> plateauParts, Mask plateauRing)
    {
        var reached = Reachability.Flood(blocked, Origin());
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

        for (var i = 0; i < plateauParts.Count; i++)
        {
            if (TopCell(plateauParts[i], plateauRing, _reserved) is { } top && !reached[top.X, top.Y])
            {
                return ($"O topo do platô platos[{i}] no tile ({top.X}, {top.Y})", new[] { top });
            }
        }

        return (null, Array.Empty<(int, int)>());
    }

    /// <summary>
    /// Célula do topo (platô fora da borda) mais perto do centro do platô,
    /// ignorando as células de <paramref name="excluded"/> (a reserva dos
    /// carimbos, que no topo só existe com <c>sobrePlato</c>).
    /// </summary>
    public static (int X, int Y)? TopCell(Mask part, Mask ring, Mask? excluded = null)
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
                if (!part[x, y] || ring[x, y] || (excluded is not null && excluded[x, y]))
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
                    if (!_water.Inside(bx, by) || _overWaterReserved[bx, by])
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

    private MapLayers Paint(Composition c)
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

        return new MapLayers(ground, ground2, decoration, collision, new uint[size], new uint[size]);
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
