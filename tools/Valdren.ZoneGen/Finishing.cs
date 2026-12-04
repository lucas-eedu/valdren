using Valdren.Shared.World;

namespace Valdren.ZoneGen;

/// <summary>
/// Camadas de tiles do mapa em montagem, na ordem do <c>.tmj</c>.
/// </summary>
/// <param name="Ground">Camada <c>chao</c>.</param>
/// <param name="Ground2">Camada <c>chao_2</c>.</param>
/// <param name="Decoration">Camada <c>decoracao</c>.</param>
/// <param name="Collision">Camada <c>colisao</c>.</param>
/// <param name="Objects">Camada <c>objetos</c>.</param>
/// <param name="Above">Camada <c>acima</c>.</param>
public sealed record MapLayers(uint[] Ground, uint[] Ground2, uint[] Decoration, uint[] Collision, uint[] Objects, uint[] Above);

/// <summary>Área de um carimbo colado: canto, tamanho e se foi colado com <c>sobreAgua</c>.</summary>
public sealed record StampArea(string Name, int X, int Y, int Width, int Height, bool OverWater);

/// <summary>
/// Acabamento (#225): o padrão da Vila de Tharn feita à mão levado ao gerador.
/// Transição dos pisos dos carimbos, grama recortando por cima dos pisos
/// duros, água dos carimbos <c>sobreAgua</c> com a margem do bloco de água,
/// composição de objetos junto às construções, manchas de grama florida e
/// detalhes de chão. Nenhuma passada escreve na camada <c>colisao</c>, e o
/// <c>chao</c> só troca um tile por outro com o mesmo <c>colide</c>: a grade
/// bloqueada não muda. Tudo sai do hash e do ruído da semente (determinístico).
/// </summary>
public sealed class Finishing
{
    /// <summary>Nome do bloco das manchas de grama florida.</summary>
    public const string FlowerBlock = "grama_florida";

    private const ulong ChannelStampFloor = 0xE00;
    private const ulong ChannelComposition = 0xF00;
    private const ulong ChannelFlower = 0x1000;
    private const ulong ChannelDetail = 0x1100;
    private const ulong ChannelDetailNoise = 0x1200;
    private const ulong ChannelGrassUnder = 0x1300;
    private const int FillPasses = 3;
    private const int CompositionMin = 2;
    private const int CompositionMax = 3;

    private static readonly (int Dx, int Dy)[] Neighbors8 =
    {
        (0, -1), (0, 1), (-1, 0), (1, 0), (-1, -1), (1, -1), (-1, 1), (1, 1),
    };

    private static readonly (int Dx, int Dy)[] Neighbors4 = { (0, -1), (0, 1), (-1, 0), (1, 0) };

    private readonly int _width;
    private readonly int _height;
    private readonly FinishingSettings _settings;
    private readonly TerrainBlocks _blocks;
    private readonly GeneratorTilesets _list;
    private readonly IReadOnlyList<ZoneTileset> _tilesets;
    private readonly ulong _seed;
    private readonly int _terrainIndex;
    private readonly TerrainBlock _grass;
    private readonly TerrainBlock _waterBlock;
    private readonly List<TerrainBlock> _materials;
    private readonly Dictionary<int, int> _materialOf = new();
    private readonly Dictionary<int, int> _floorOf = new();
    private readonly HashSet<int> _waterTiles = new();
    private readonly HashSet<int> _grassTiles;

    /// <summary>Cria o acabamento para um mapa.</summary>
    /// <param name="width">Largura do mapa, em tiles.</param>
    /// <param name="height">Altura do mapa, em tiles.</param>
    /// <param name="settings">Configuração <c>acabamento</c> (da zona ou do <c>terreno.json</c>).</param>
    /// <param name="blocks">Blocos de transição.</param>
    /// <param name="waterBlock">Bloco da água no <c>chao</c> (<c>blocoAgua</c>).</param>
    /// <param name="list">Lista dos tilesets do gerador.</param>
    /// <param name="tilesets">Os tilesets, na ordem da lista.</param>
    /// <param name="seed">Semente da zona.</param>
    public Finishing(int width, int height, FinishingSettings settings, TerrainBlocks blocks, string waterBlock, GeneratorTilesets list, IReadOnlyList<ZoneTileset> tilesets, ulong seed)
    {
        _width = width;
        _height = height;
        _settings = settings;
        _blocks = blocks;
        _list = list;
        _tilesets = tilesets;
        _seed = seed;
        _terrainIndex = list.IndexOf(blocks.Tileset);
        _grass = blocks.Find("grama") ?? throw new GenerationException("o acabamento precisa do bloco 'grama' em lpc-terreno-blocos.json.");
        _waterBlock = blocks.Find(waterBlock)!;
        _materials = settings.MaterialBlocks.Select(n => blocks.Find(n)!).ToList();
        for (var b = 0; b < _materials.Count; b++)
        {
            foreach (var tile in TilesOf(_materials[b]))
            {
                _materialOf.TryAdd(tile, b);
            }
        }

        for (var f = 0; f < settings.HardFloors.Count; f++)
        {
            foreach (var row in settings.HardFloors[f].Tiles)
            {
                foreach (var tile in row)
                {
                    _floorOf.TryAdd(tile, f);
                }
            }
        }

        foreach (var block in blocks.Blocks.Where(b => b.Name.StartsWith("agua", StringComparison.Ordinal)))
        {
            _waterTiles.UnionWith(TilesOf(block));
        }

        _grassTiles = blocks.GrassBase.Append(_grass.Roles[TileRole.Center]).ToHashSet();
    }

    /// <summary>Ids locais de todas as peças e variações de um bloco.</summary>
    public static HashSet<int> TilesOf(TerrainBlock block) => block.Roles.Values.Concat(block.Variations).ToHashSet();

    // ------------------------------------------------------------ apoio

    private int Index(int x, int y) => (y * _width) + x;

    private bool Inside(int x, int y) => x >= 0 && y >= 0 && x < _width && y < _height;

    /// <summary>Id local do <c>lpc-terreno</c> do GID, ou -1 se for vazio ou de outro tileset.</summary>
    private int TerrainLocal(uint gid)
    {
        if (gid == 0 || _terrainIndex < 0)
        {
            return -1;
        }

        var (index, local) = _list.Split(gid);
        return index == _terrainIndex ? local : -1;
    }

    private uint TerrainGid(int local) => _list.Gid(_terrainIndex, local);

    private bool Collides(uint gid)
    {
        if (gid == 0)
        {
            return false;
        }

        var (index, local) = _list.Split(gid);
        return _tilesets[index].Collides(local);
    }

    /// <summary>Troca o tile do <c>chao</c> só se o <c>colide</c> não muda.</summary>
    private static void SetGround(MapLayers layers, int i, uint gid, Func<uint, bool> collides)
    {
        if (collides(layers.Ground[i]) == collides(gid))
        {
            layers.Ground[i] = gid;
        }
    }

    private bool IsGrassGround(uint gid) => _grassTiles.Contains(TerrainLocal(gid));

    /// <summary>Grama lisa no chão: grama base no <c>chao</c> e nada no <c>chao_2</c>.</summary>
    private bool IsGrassCell(MapLayers layers, int i) => IsGrassGround(layers.Ground[i]) && layers.Ground2[i] == 0;

    /// <summary>Piso duro da célula (índice em <c>pisosDuros</c>), ou -1.</summary>
    private int FloorAt(MapLayers layers, int i)
    {
        var top = TerrainLocal(layers.Ground2[i]);
        if (layers.Ground2[i] != 0)
        {
            return top >= 0 && _floorOf.TryGetValue(top, out var f2) ? f2 : -1;
        }

        var bottom = TerrainLocal(layers.Ground[i]);
        return bottom >= 0 && _floorOf.TryGetValue(bottom, out var f) ? f : -1;
    }

    /// <summary>Bloco de material do <c>chao_2</c> (índice em <c>blocosMaterial</c>), ou -1.</summary>
    public int MaterialAt(uint ground2Gid)
    {
        var local = TerrainLocal(ground2Gid);
        return local >= 0 && _materialOf.TryGetValue(local, out var b) ? b : -1;
    }

    /// <summary>Água no <c>chao</c>: células com tile de algum bloco <c>agua*</c>.</summary>
    public Mask WaterMask(uint[] ground)
    {
        var mask = new Mask(_width, _height);
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                mask[x, y] = _waterTiles.Contains(TerrainLocal(ground[Index(x, y)]));
            }
        }

        return mask;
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

    private static int PickWeighted(IReadOnlyList<int> weights, ulong value)
    {
        var total = weights.Sum();
        var pick = (int)(value % (ulong)total);
        for (var k = 0; k < weights.Count; k++)
        {
            if (pick < weights[k])
            {
                return k;
            }

            pick -= weights[k];
        }

        return weights.Count - 1;
    }

    // ------------------------------------------------------------ pisos dos carimbos

    /// <summary>
    /// Transição dos pisos dos carimbos, depois da colagem. Só mexe nos
    /// retângulos dos carimbos (inclusive pontes) com margem: pisos duros
    /// ganham a grama recortando por cima; pisos de material ganham as peças
    /// do papel (faixa de 1 tile fica no miolo, com a grama recortando por
    /// cima dela); água de carimbo <c>sobreAgua</c> ganha a margem do bloco
    /// de água.
    /// </summary>
    public void StampFloors(MapLayers layers, IReadOnlyList<StampArea> areas)
    {
        if (areas.Count == 0)
        {
            return;
        }

        var inside = new Mask(_width, _height);
        var near = new Mask(_width, _height);
        var wide = new Mask(_width, _height);
        var waterArea = new Mask(_width, _height);
        var overWater = new Mask(_width, _height);
        foreach (var a in areas)
        {
            MarkRect(inside, a.X, a.Y, a.X + a.Width - 1, a.Y + a.Height - 1);
            MarkRect(near, a.X - 1, a.Y - 1, a.X + a.Width, a.Y + a.Height);
            MarkRect(wide, a.X - 2, a.Y - 2, a.X + a.Width + 1, a.Y + a.Height + 1);
            if (a.OverWater)
            {
                MarkRect(waterArea, a.X - 2, a.Y - 2, a.X + a.Width + 1, a.Y + a.Height + 1);
                MarkRect(overWater, a.X, a.Y, a.X + a.Width - 1, a.Y + a.Height - 1);
            }
        }

        var size = _width * _height;
        var floor = new int[size];
        for (var i = 0; i < size; i++)
        {
            floor[i] = FloorAt(layers, i);
        }

        bool IsFloor(int x, int y) => Inside(x, y) && floor[Index(x, y)] >= 0;

        // Tabuleiro dos carimbos sobreAgua: piso duro dentro do retângulo. A
        // água continua por baixo dele, então ele conta como água nos papéis.
        var deck = new Mask(_width, _height);
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                deck[x, y] = overWater[x, y] && floor[Index(x, y)] >= 0;
            }
        }

        HardFloors(layers, near, floor, IsFloor);
        Materials(layers, inside, wide, floor, IsFloor);
        StampWater(layers, waterArea, deck);
    }

    /// <summary>
    /// Grama vizinha (de 8) de um piso duro: o piso no <c>chao</c> e a peça
    /// do bloco <c>grama</c> no <c>chao_2</c> (linhas 80–87 do script da Vila).
    /// </summary>
    private void HardFloors(MapLayers layers, Mask near, int[] floor, Func<int, int, bool> isFloor)
    {
        if (_settings.HardFloors.Count == 0)
        {
            return;
        }

        var changes = new List<(int I, uint Ground, uint Ground2)>();
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                var i = Index(x, y);
                if (!near[x, y] || floor[i] >= 0 || !IsGrassCell(layers, i))
                {
                    continue;
                }

                var role = Transitions.GrassOverRole(isFloor, x, y);
                if (role == TileRole.None)
                {
                    continue;
                }

                var f = FirstNeighbor(x, y, (px, py) => isFloor(px, py) ? floor[Index(px, py)] : -1);
                changes.Add((i, TerrainGid(_settings.HardFloors[f].TileAt(x, y)), TerrainGid(_grass.Roles[role])));
            }
        }

        foreach (var (i, ground, ground2) in changes)
        {
            SetGround(layers, i, ground, Collides);
            layers.Ground2[i] = ground2;
        }
    }

    /// <summary>Grama base para o <c>chao</c> da célula, escolhida pelo hash.</summary>
    private int GrassUnder(int x, int y)
    {
        var grass = _blocks.GrassBase;
        return grass[(int)(Noise.Hash(x, y, _seed, ChannelGrassUnder) % (ulong)grass.Count)];
    }

    /// <summary>Valor do primeiro vizinho (de 8, na ordem norte, sul, oeste, leste e diagonais) que não é -1.</summary>
    private static int FirstNeighbor(int x, int y, Func<int, int, int> value)
    {
        foreach (var (dx, dy) in Neighbors8)
        {
            var v = value(x + dx, y + dy);
            if (v >= 0)
            {
                return v;
            }
        }

        return -1;
    }

    /// <summary>
    /// Pisos de material: completa faixas de 1 tile livres entre células do
    /// mesmo bloco dentro do retângulo dos carimbos (<paramref name="fillArea"/>;
    /// a margem reservada não vira piso), pinta cada célula com a peça do
    /// papel e, nas faixas sem peça, deixa o miolo e põe a grama recortando
    /// por cima nas vizinhas (linhas 197–251 do script da Vila).
    /// </summary>
    private void Materials(MapLayers layers, Mask fillArea, Mask wide, int[] floor, Func<int, int, bool> isFloor)
    {
        if (_materials.Count == 0)
        {
            return;
        }

        var size = _width * _height;
        var owner = new int[size];

        // Material que o carimbo traz no chao (como a mata_escura do
        // santuário): entra na máscara do bloco. Com o chao_2 vazio, a célula
        // é levada para o chao_2, por cima da grama, e ganha a peça do papel.
        var under = new int[size];
        var lift = new bool[size];
        for (var i = 0; i < size; i++)
        {
            owner[i] = MaterialAt(layers.Ground2[i]);
            under[i] = fillArea[i % _width, i / _width] ? MaterialAt(layers.Ground[i]) : -1;
            if (owner[i] < 0 && layers.Ground2[i] == 0 && under[i] >= 0)
            {
                owner[i] = under[i];
                lift[i] = true;
            }
        }

        int OwnerAt(int x, int y) => Inside(x, y) ? owner[Index(x, y)] : -1;

        // Faixas de 1 tile livres entre células do mesmo bloco viram do bloco.
        for (var pass = 0; pass < FillPasses; pass++)
        {
            var fill = new List<(int I, int Block)>();
            for (var y = 1; y < _height - 1; y++)
            {
                for (var x = 1; x < _width - 1; x++)
                {
                    var i = Index(x, y);
                    if (!fillArea[x, y] || owner[i] >= 0 || layers.Ground2[i] != 0 || layers.Objects[i] != 0 || layers.Above[i] != 0
                        || layers.Collision[i] != 0 || floor[i] >= 0 || Collides(layers.Ground[i]))
                    {
                        continue;
                    }

                    var w = OwnerAt(x - 1, y);
                    var n = OwnerAt(x, y - 1);
                    var b = w >= 0 && w == OwnerAt(x + 1, y) ? w : n >= 0 && n == OwnerAt(x, y + 1) ? n : -1;
                    if (b >= 0)
                    {
                        fill.Add((i, b));
                    }
                }
            }

            foreach (var (i, b) in fill)
            {
                owner[i] = b;
            }

            if (fill.Count == 0)
            {
                break;
            }
        }

        var thin = new int[size];
        Array.Fill(thin, -1);
        for (var b = 0; b < _materials.Count; b++)
        {
            var block = _materials[b];
            var mask = new Mask(_width, _height);
            for (var i = 0; i < size; i++)
            {
                mask[i % _width, i / _width] = owner[i] == b || under[i] == b;
            }

            var centers = block.Variations.Append(block.Roles[TileRole.Center]).ToHashSet();
            for (var y = 0; y < _height; y++)
            {
                for (var x = 0; x < _width; x++)
                {
                    var i = Index(x, y);
                    if (!wide[x, y])
                    {
                        continue;
                    }

                    if (owner[i] != b)
                    {
                        // Material do chao coberto por outro material do chao_2:
                        // na beira, o chao vira grama, para a borda de cima
                        // assentar na grama e não numa divisa reta.
                        if (under[i] == b && owner[i] >= 0 && Transitions.RoleOf(mask, x, y) != TileRole.Center)
                        {
                            SetGround(layers, i, TerrainGid(GrassUnder(x, y)), Collides);
                        }

                        continue;
                    }

                    if (lift[i])
                    {
                        layers.Ground2[i] = layers.Ground[i];
                        SetGround(layers, i, TerrainGid(GrassUnder(x, y)), Collides);
                    }

                    var role = Transitions.RoleOf(mask, x, y);
                    var current = TerrainLocal(layers.Ground2[i]);
                    if (role == TileRole.None)
                    {
                        thin[i] = b;
                        if (!centers.Contains(current))
                        {
                            layers.Ground2[i] = TerrainGid(block.Roles[TileRole.Center]);
                        }

                        continue;
                    }

                    if (role == TileRole.Center)
                    {
                        if (!centers.Contains(current))
                        {
                            layers.Ground2[i] = TerrainGid(Transitions.TileFor(block, role, x, y, _seed, ChannelStampFloor + (ulong)b));
                        }

                        continue;
                    }

                    layers.Ground2[i] = TerrainGid(block.Roles[role]);

                    // Por baixo da borda: o piso duro, se ela encosta num; senão, grama base.
                    var f = -1;
                    foreach (var (dx, dy) in Neighbors4)
                    {
                        if (isFloor(x + dx, y + dy))
                        {
                            f = floor[Index(x + dx, y + dy)];
                            break;
                        }
                    }

                    if (f >= 0)
                    {
                        SetGround(layers, i, TerrainGid(_settings.HardFloors[f].TileAt(x, y)), Collides);
                    }
                    else if (!IsGrassGround(layers.Ground[i]) && (under[i] < 0 || under[i] == b))
                    {
                        // Outro material do carimbo no chao fica por baixo; a
                        // passada dele troca por grama se ali for a beira dele.
                        SetGround(layers, i, TerrainGid(GrassUnder(x, y)), Collides);
                    }
                }
            }
        }

        // Grama recortando por cima das faixas de 1 tile.
        int ThinAt(int x, int y) => Inside(x, y) ? thin[Index(x, y)] : -1;
        var changes = new List<(int I, uint Ground, uint Ground2)>();
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                var i = Index(x, y);
                if (!wide[x, y] || owner[i] >= 0 || floor[i] >= 0 || !IsGrassCell(layers, i))
                {
                    continue;
                }

                var role = Transitions.GrassOverRole((px, py) => ThinAt(px, py) >= 0, x, y);
                if (role == TileRole.None)
                {
                    continue;
                }

                var b = FirstNeighbor(x, y, ThinAt);
                changes.Add((i, TerrainGid(_materials[b].Roles[TileRole.Center]), TerrainGid(_grass.Roles[role])));
            }
        }

        foreach (var (i, ground, ground2) in changes)
        {
            SetGround(layers, i, ground, Collides);
            layers.Ground2[i] = ground2;
        }
    }

    /// <summary>
    /// Água dos carimbos <c>sobreAgua</c>: as células de água da área ganham
    /// os papéis do bloco de água do <c>chao</c> (como a poça do cais da
    /// Vila). As células do tabuleiro (<paramref name="deck"/>) contam como
    /// água nos papéis, porque a água continua por baixo da ponte: a faixa de
    /// água entre o tabuleiro e a grama ganha a borda do lado da grama. A água
    /// continua água, com o mesmo <c>colide</c>.
    /// </summary>
    private void StampWater(MapLayers layers, Mask area, Mask deck)
    {
        var water = WaterMask(layers.Ground);
        var roles = water.Clone();
        roles.UnionWith(deck);
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                if (!area[x, y] || !water[x, y])
                {
                    continue;
                }

                var role = Transitions.RoleOf(roles, x, y);
                var tile = role == TileRole.None ? _waterBlock.Roles[TileRole.Center] : _waterBlock.Roles[role];
                SetGround(layers, Index(x, y), TerrainGid(tile), Collides);
            }
        }
    }

    // ------------------------------------------------------------ composição

    /// <summary>
    /// Composição: para cada carimbo da lista <c>composicao.carimbos</c>, até
    /// <c>porCarimbo</c> objetos num anel de 2 a 3 tiles em volta do
    /// retângulo, nos lados oeste, leste e norte (o sul é a frente das
    /// construções). Os objetos entram pelo <paramref name="placer"/>, que
    /// respeita a máscara proibida. Devolve os índices dos objetos no placer.
    /// </summary>
    public List<int> Compose(ObjectPlacer placer, WorldObjectCatalog catalog, IReadOnlyList<StampArea> stamps)
    {
        var indices = new List<int>();
        var settings = _settings.Composition;
        if (settings.PerStamp == 0 || settings.Objects.Count == 0)
        {
            return indices;
        }

        var weights = settings.Objects.Select(o => o.Weight).ToList();
        for (var k = 0; k < stamps.Count; k++)
        {
            var stamp = stamps[k];
            if (!settings.Stamps.Contains(stamp.Name))
            {
                continue;
            }

            var channel = ChannelComposition + (ulong)k;
            var candidates = RingAnchors(stamp)
                .OrderBy(c => Noise.Hash(c.X, c.Y, _seed, channel))
                .ThenBy(c => c.Y)
                .ThenBy(c => c.X)
                .ToList();
            var placed = 0;
            foreach (var (ax, ay) in candidates)
            {
                if (placed >= settings.PerStamp)
                {
                    break;
                }

                var first = PickWeighted(weights, Noise.Hash(ax, ay, _seed, channel + 64));
                for (var m = 0; m < settings.Objects.Count; m++)
                {
                    var obj = catalog.Find(settings.Objects[(first + m) % settings.Objects.Count].Name)!;
                    if (!NotSouth(obj, ax, ay, stamp))
                    {
                        continue;
                    }

                    if (placer.TryPlace(obj, ax, ay))
                    {
                        indices.Add(placer.Count - 1);
                        placed++;
                        break;
                    }
                }
            }
        }

        return indices;
    }

    /// <summary>
    /// Distância (Chebyshev) da célula ao retângulo do carimbo: 0 dentro, 1
    /// na margem, e assim por diante.
    /// </summary>
    public static int DistanceToStamp(StampArea stamp, int x, int y)
    {
        var dx = Math.Max(Math.Max(stamp.X - x, 0), x - (stamp.X + stamp.Width - 1));
        var dy = Math.Max(Math.Max(stamp.Y - y, 0), y - (stamp.Y + stamp.Height - 1));
        return Math.Max(dx, dy);
    }

    /// <summary>Âncoras do anel de composição: distância 2 a 3, sem passar da última fileira do carimbo para o sul.</summary>
    private IEnumerable<(int X, int Y)> RingAnchors(StampArea stamp)
    {
        for (var y = stamp.Y - CompositionMax; y <= stamp.Y + stamp.Height - 1; y++)
        {
            for (var x = stamp.X - CompositionMax; x <= stamp.X + stamp.Width - 1 + CompositionMax; x++)
            {
                var d = DistanceToStamp(stamp, x, y);
                if (Inside(x, y) && d >= CompositionMin && d <= CompositionMax)
                {
                    yield return (x, y);
                }
            }
        }
    }

    /// <summary>Nenhuma célula do objeto passa da última fileira do carimbo para o sul.</summary>
    private static bool NotSouth(WorldObject obj, int anchorX, int anchorY, StampArea stamp)
    {
        var oy = anchorY - obj.Anchor.Dy;
        return obj.Cells.All(c => oy + c.Dy <= stamp.Y + stamp.Height - 1);
    }

    // ------------------------------------------------------------ manchas floridas

    /// <summary>
    /// Manchas de grama florida: retângulos com posição e tamanho por hash,
    /// pintados com o bloco <c>grama_florida</c> no <c>chao_2</c> só se o
    /// retângulo e 1 tile em volta estão em grama lisa, sem nada nas outras
    /// camadas e fora de <paramref name="forbidden"/>. Isolados, sempre têm
    /// peça válida. Devolve as células pintadas.
    /// </summary>
    public Mask FlowerPatches(MapLayers layers, Mask forbidden)
    {
        var result = new Mask(_width, _height);
        var s = _settings.FlowerPatches;
        if (s.Attempts == 0)
        {
            return result;
        }

        var block = _blocks.Find(FlowerBlock)!;
        for (var k = 0; k < s.Attempts; k++)
        {
            var h = Noise.Hash(k, 0, _seed, ChannelFlower);
            var w = s.MinWidth + (int)((h >> 8) % (ulong)(s.MaxWidth - s.MinWidth + 1));
            var hh = s.MinHeight + (int)((h >> 16) % (ulong)(s.MaxHeight - s.MinHeight + 1));
            var x0 = (int)((h >> 24) % (ulong)_width);
            var y0 = (int)((h >> 44) % (ulong)_height);
            if (x0 + w > _width || y0 + hh > _height)
            {
                continue;
            }

            var free = true;
            for (var y = y0 - 1; y <= y0 + hh && free; y++)
            {
                for (var x = x0 - 1; x <= x0 + w && free; x++)
                {
                    if (!Inside(x, y))
                    {
                        continue;
                    }

                    var i = Index(x, y);
                    free = !forbidden[x, y] && IsGrassCell(layers, i) && layers.Decoration[i] == 0 && layers.Objects[i] == 0
                        && layers.Above[i] == 0 && layers.Collision[i] == 0;
                }
            }

            if (!free)
            {
                continue;
            }

            var mask = new Mask(_width, _height);
            MarkRect(mask, x0, y0, x0 + w - 1, y0 + hh - 1);
            Transitions.Paint(mask, block, layers.Ground2, _seed, ChannelFlower + 1);
            result.UnionWith(mask);
        }

        return result;
    }

    // ------------------------------------------------------------ detalhes

    /// <summary>
    /// Detalhes de chão (tufos e pedrinhas) na <c>decoracao</c>, só em grama
    /// lisa sem nada nas outras camadas e fora de <paramref name="forbidden"/>.
    /// A chance é <c>densidade × ((1 − agrupamento) + agrupamento × 2 × ruído)</c>;
    /// nas vizinhas (de 4) do caminho ou de uma borda de material, é a
    /// <c>densidadeBeira</c>. Devolve as células com detalhe.
    /// </summary>
    public Mask Details(MapLayers layers, Mask forbidden, Mask pathMask)
    {
        var result = new Mask(_width, _height);
        var s = _settings.Details;
        var weights = s.Tiles.Select(t => t.Weight).ToList();
        for (var y = 0; y < _height; y++)
        {
            for (var x = 0; x < _width; x++)
            {
                var i = Index(x, y);
                if (forbidden[x, y] || !IsGrassCell(layers, i) || layers.Decoration[i] != 0 || layers.Objects[i] != 0
                    || layers.Above[i] != 0 || layers.Collision[i] != 0)
                {
                    continue;
                }

                var edge = false;
                foreach (var (dx, dy) in Neighbors4)
                {
                    var nx = x + dx;
                    var ny = y + dy;
                    if (Inside(nx, ny) && (pathMask[nx, ny] || MaterialAt(layers.Ground2[Index(nx, ny)]) >= 0))
                    {
                        edge = true;
                        break;
                    }
                }

                double chance;
                if (edge)
                {
                    chance = s.EdgeDensity;
                }
                else
                {
                    var noise = Noise.Fractal2D(x, y, s.Scale, 2, _seed, ChannelDetailNoise);
                    chance = s.Density * ((1.0 - s.Clustering) + (s.Clustering * 2.0 * noise));
                }

                var hash = Noise.Hash(x, y, _seed, ChannelDetail);
                if ((hash >> 11) * (1.0 / 9007199254740992.0) >= chance)
                {
                    continue;
                }

                var tile = s.Tiles[PickWeighted(weights, hash & 0xFFFFFFFFUL)].Tile;
                layers.Decoration[i] = TerrainGid(tile);
                result[x, y] = true;
            }
        }

        return result;
    }
}
