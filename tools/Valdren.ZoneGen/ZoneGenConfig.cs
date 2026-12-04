using System.Globalization;
using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.ZoneGen;

/// <summary>
/// Configuração inválida (do <c>terreno.json</c>, dos blocos ou da zona). A
/// mensagem cita o arquivo e o campo. Vira o código de saída 2.
/// </summary>
public sealed class ConfigException : Exception
{
    /// <summary>Cria o erro citando o arquivo.</summary>
    public ConfigException(string file, string problem)
        : base($"Configuração inválida em '{file}': {problem}")
    {
        File = file;
    }

    /// <summary>Arquivo com o problema.</summary>
    public string File { get; }
}

/// <summary>Mancha de terreno por ruído no <c>chao_2</c>.</summary>
/// <param name="Block">Nome do bloco.</param>
/// <param name="Scale">Tamanho das manchas, em tiles.</param>
/// <param name="Coverage">Fração da zona coberta antes da limpeza (0 a 1).</param>
public sealed record PatchSettings(string Block, double Scale, double Coverage);

/// <summary>Larguras mínima e máxima de um curso de água, em tiles.</summary>
public sealed record WidthRange(double Min, double Max);

/// <summary>
/// Parâmetros gerais do gerador, de <c>data/geracao/terreno.json</c>. Todos
/// provisórios (ver <c>docs/design/2026-12-03-valores-provisorios-gerador-de-terreno.md</c>).
/// </summary>
public sealed record TerrainSettings(
    int DefaultWidth,
    int DefaultHeight,
    int CollisionTile,
    double GrassScale,
    IReadOnlyList<PatchSettings> Patches,
    string WaterBlock,
    string SandBlock,
    WidthRange River,
    WidthRange Stream,
    double RiverWidthScale,
    double ShoreIrregularity,
    double ShoreScale,
    double LakeIrregularity,
    int SandRing,
    double SandCoverage,
    double SandScale,
    int CrossingWidth,
    string PlateauBlock,
    string RampBlock,
    int RampWidth,
    int PointProtection,
    int ExitProtection,
    int PassageWidth,
    PathSettings Path,
    VegetationSettings Vegetation,
    IReadOnlyList<BridgeConfig> Bridges,
    DensitySettings Density,
    FinishingSettings Finishing);

/// <summary>
/// Piso duro (<c>acabamento.pisosDuros</c>): padrão de tiles do <c>lpc-terreno</c>
/// que se repete pela posição (<c>x % largura</c>, <c>y % altura</c>).
/// </summary>
/// <param name="Name">Nome do piso (espinha, lajota, deque...).</param>
/// <param name="Tiles">Linhas do padrão, em ids locais.</param>
public sealed record HardFloor(string Name, IReadOnlyList<IReadOnlyList<int>> Tiles)
{
    /// <summary>Largura do padrão, em tiles.</summary>
    public int Width => Tiles[0].Count;

    /// <summary>Altura do padrão, em tiles.</summary>
    public int Height => Tiles.Count;

    /// <summary>Id local do tile do padrão na célula (x, y) do mapa.</summary>
    public int TileAt(int x, int y) => Tiles[y % Height][x % Width];
}

/// <summary>Tile de detalhe com peso (<c>acabamento.detalhes.tiles</c>).</summary>
public sealed record WeightedTile(int Tile, int Weight);

/// <summary>Detalhes de chão na <c>decoracao</c> (<c>acabamento.detalhes</c>).</summary>
/// <param name="Tiles">Tiles do <c>lpc-terreno</c>, com peso.</param>
/// <param name="Density">Chance média de cada célula de grama lisa ganhar um detalhe.</param>
/// <param name="EdgeDensity">Chance nas células vizinhas (de 4) do caminho ou de uma borda de material.</param>
/// <param name="Clustering">Agrupamento (0 espalha por igual, 1 concentra pelo ruído).</param>
/// <param name="Scale">Escala do ruído do agrupamento, em tiles.</param>
public sealed record DetailSettings(IReadOnlyList<WeightedTile> Tiles, double Density, double EdgeDensity, double Clustering, double Scale);

/// <summary>Manchas de grama florida em retângulos isolados (<c>acabamento.manchasFloridas</c>).</summary>
public sealed record FlowerPatchSettings(int Attempts, int MinWidth, int MaxWidth, int MinHeight, int MaxHeight);

/// <summary>Anel de árvores em volta das clareiras (<c>acabamento.bordaClareira</c>).</summary>
/// <param name="Width">Largura do anel, em tiles (0 desliga).</param>
/// <param name="Density">Chance de cada célula do anel virar âncora de objeto da floresta.</param>
public sealed record ClearingBorderSettings(int Width, double Density);

/// <summary>Objetos junto às construções dos carimbos (<c>acabamento.composicao</c>).</summary>
/// <param name="Objects">Objetos, com peso.</param>
/// <param name="PerStamp">Quantos objetos, no máximo, por carimbo.</param>
/// <param name="Stamps">Nomes dos carimbos que ganham objetos.</param>
public sealed record CompositionSettings(IReadOnlyList<WeightedObject> Objects, int PerStamp, IReadOnlyList<string> Stamps);

/// <summary>
/// Acabamento (#225): o padrão da Vila feita à mão levado ao gerador. Todos
/// os valores são provisórios (ver
/// <c>docs/design/2026-12-04-valores-provisorios-acabamento-do-gerador.md</c>).
/// </summary>
public sealed record FinishingSettings(
    IReadOnlyList<string> MaterialBlocks,
    IReadOnlyList<HardFloor> HardFloors,
    DetailSettings Details,
    FlowerPatchSettings FlowerPatches,
    ClearingBorderSettings ClearingBorder,
    CompositionSettings Composition);

/// <summary>Caminhos de terra entre os alvos da zona (<c>caminho</c> em <c>terreno.json</c>).</summary>
/// <param name="Block">Bloco pintado no <c>chao_2</c>.</param>
/// <param name="MinWidth">Largura mínima, em tiles.</param>
/// <param name="MaxWidth">Largura máxima, em tiles.</param>
/// <param name="WidthScale">Escala do ruído 1D da largura, em células do traçado.</param>
/// <param name="CurveWeight">Peso do ruído no custo de cada passo (curvas).</param>
/// <param name="CurveScale">Escala do ruído das curvas, em tiles.</param>
/// <param name="WaterCost">Custo extra de cada célula de água no traçado.</param>
public sealed record PathSettings(
    string Block,
    int MinWidth,
    int MaxWidth,
    double WidthScale,
    double CurveWeight,
    double CurveScale,
    double WaterCost);

/// <summary>Objeto de uma lista ponderada de vegetação.</summary>
public sealed record WeightedObject(string Name, int Weight);

/// <summary>Vegetação por densidade (<c>vegetacao</c>).</summary>
/// <param name="ForestBorder">Largura da faixa de floresta na borda do mapa, em tiles.</param>
/// <param name="ForestDensity">Chance de cada célula da floresta virar âncora de objeto.</param>
/// <param name="FieldDensity">Chance de cada célula do campo virar âncora de objeto.</param>
/// <param name="ForestObjects">Objetos da floresta, com peso.</param>
/// <param name="FieldObjects">Objetos do campo, com peso; também usados no passe de densidade mínima.</param>
public sealed record VegetationSettings(
    int ForestBorder,
    double ForestDensity,
    double FieldDensity,
    IReadOnlyList<WeightedObject> ForestObjects,
    IReadOnlyList<WeightedObject> FieldObjects);

/// <summary>Carimbo de ponte: arquivo, orientação do tabuleiro e vão máximo de água, em tiles.</summary>
public sealed record BridgeConfig(string File, string Orientation, int Span);

/// <summary>Densidade mínima (<c>densidade</c>): lado da janela e bloco da mancha de correção.</summary>
public sealed record DensitySettings(int Window, string CorrectionBlock);

/// <summary>Área de floresta ou clareira: retângulo ou elipse.</summary>
public sealed record AreaConfig(
    bool IsRect,
    int RectX,
    int RectY,
    int RectWidth,
    int RectHeight,
    Vec Center,
    double RadiusX,
    double RadiusY)
{
    /// <summary>Diz se a célula está na área.</summary>
    public bool Contains(int x, int y)
    {
        if (IsRect)
        {
            return x >= RectX && x < RectX + RectWidth && y >= RectY && y < RectY + RectHeight;
        }

        var qx = (x + 0.5 - Center.X) / RadiusX;
        var qy = (y + 0.5 - Center.Y) / RadiusY;
        return (qx * qx) + (qy * qy) <= 1.0;
    }
}

/// <summary>
/// Carimbo colado na zona, com o canto superior esquerdo em (x, y). Com
/// <paramref name="OverWater"/> (<c>sobreAgua</c>), a reserva do carimbo não
/// tira a água: rios e lagos seguem como se o carimbo não existisse. Com
/// <paramref name="OnPlateau"/> (<c>sobrePlato</c>), a reserva não tira o
/// platô: o carimbo fica no topo, sem borda bloqueada em volta, e precisa
/// ficar inteiro (com 1 tile a mais) no topo de um platô.
/// </summary>
public sealed record StampPlacement(string File, int X, int Y, bool OverWater = false, bool OnPlateau = false);

/// <summary>Ponto (x, y) em tiles, com fração.</summary>
public readonly record struct Vec(double X, double Y);

/// <summary>Travessia de um rio: faixa de areia que interrompe a água.</summary>
public sealed record CrossingConfig(Vec Point, int Width);

/// <summary>Rio ou riacho: linha poligonal com largura variável.</summary>
public sealed record RiverConfig(string Kind, IReadOnlyList<Vec> Points, WidthRange Width, IReadOnlyList<CrossingConfig> Crossings);

/// <summary>Lago: centro e raio, com borda irregular.</summary>
public sealed record LakeConfig(Vec Center, double Radius);

/// <summary>Rampa de um platô: lado e posição ao longo do lado (coluna ou fileira); <c>null</c> é o meio.</summary>
public sealed record RampConfig(string Side, int? Position);

/// <summary>
/// Platô: retângulo (<see cref="RectX"/>...) ou elipse (<see cref="Center"/> e
/// raios), com as rampas (vazia = duas em lados opostos, pela semente).
/// </summary>
public sealed record PlateauConfig(
    bool IsRect,
    int RectX,
    int RectY,
    int RectWidth,
    int RectHeight,
    Vec Center,
    double RadiusX,
    double RadiusY,
    IReadOnlyList<RampConfig> Ramps);

/// <summary>Saída da zona, gravada na camada <c>saidas</c>.</summary>
public sealed record ExitConfig(
    string Name,
    int X,
    int Y,
    int Width,
    int Height,
    string DestinationZone,
    int DestinationX,
    int DestinationY,
    bool Reserved);

/// <summary>Ponto da zona, gravado na camada <c>pontos</c>.</summary>
public sealed record PointConfig(
    string Name,
    string Type,
    string? Id,
    int X,
    int Y,
    int? Quantity,
    int? Radius,
    int? Level,
    int? Respawn);

/// <summary>Configuração de uma zona (<c>data/geracao/zonas/&lt;id&gt;.json</c>).</summary>
public sealed record ZoneConfig(
    int Seed,
    int Width,
    int Height,
    IReadOnlyList<PatchSettings> Patches,
    IReadOnlyList<RiverConfig> Rivers,
    IReadOnlyList<LakeConfig> Lakes,
    IReadOnlyList<PlateauConfig> Plateaus,
    IReadOnlyList<ExitConfig> Exits,
    IReadOnlyList<PointConfig> Points,
    IReadOnlyList<AreaConfig> Forests,
    IReadOnlyList<AreaConfig> Clearings,
    IReadOnlyList<StampPlacement> Stamps,
    VegetationSettings Vegetation,
    IReadOnlyList<BridgeConfig> Bridges,
    bool Safe = false,
    string? AmbientLight = null,
    ZonePartyBonus? PartyBonus = null,
    FinishingSettings? Finishing = null);

/// <summary>Leitura e validação de <c>terreno.json</c> e da configuração da zona.</summary>
public static class ZoneGenConfig
{
    /// <summary>Tipos de ponto aceitos na configuração.</summary>
    public static readonly IReadOnlyList<string> PointTypes = new[] { "entrada", "renascimento", "monstro", "npc", "local", "coleta" };

    private static readonly string[] Sides = { "norte", "sul", "leste", "oeste" };

    /// <summary>Tilecount do <c>lpc-terreno.tsj</c>, usado quando quem chama não informa.</summary>
    public const int DefaultTerrainTileCount = 1024;

    /// <summary>
    /// Lê <c>terreno.json</c> e confere os blocos citados. Os tiles do
    /// <c>acabamento</c> precisam caber em <paramref name="terrainTileCount"/>
    /// (o tilecount do <c>lpc-terreno.tsj</c>).
    /// </summary>
    public static TerrainSettings ParseTerrain(string json, string file, TerrainBlocks blocks, WorldObjectCatalog objects, int terrainTileCount = DefaultTerrainTileCount)
    {
        using var document = Parse(json, file);
        var root = document.RootElement;
        var f = new JsonFields(file);
        f.RequireObject(root, "o arquivo");

        var river = ReadRange(f, f.RequireProperty(root, "rio", "rio"), "rio", 1);
        var stream = ReadRange(f, f.RequireProperty(root, "riacho", "riacho"), "riacho", 1);
        var sand = f.RequireProperty(root, "margemAreia", "margemAreia");
        f.RequireObject(sand, "margemAreia");
        var path = ReadPath(f, f.RequireProperty(root, "caminho", "caminho"), blocks);
        var vegetation = ReadVegetation(f, f.RequireProperty(root, "vegetacao", "vegetacao"), "vegetacao", objects);
        var bridges = ReadBridges(f, f.RequireArray(root, "pontes", "pontes"), "pontes");
        var density = ReadDensity(f, f.RequireProperty(root, "densidade", "densidade"), blocks);
        var finishing = ReadFinishing(f, f.RequireProperty(root, "acabamento", "acabamento"), blocks, objects, terrainTileCount);

        var settings = new TerrainSettings(
            DefaultWidth: f.RequireInt(root, "larguraPadrao", "larguraPadrao", 8),
            DefaultHeight: f.RequireInt(root, "alturaPadrao", "alturaPadrao", 8),
            CollisionTile: f.RequireInt(root, "tileColisao", "tileColisao", 0),
            GrassScale: f.RequirePositive(root, "escalaGramaBase", "escalaGramaBase"),
            Patches: ReadPatches(f, f.RequireArray(root, "manchas", "manchas"), "manchas", blocks),
            WaterBlock: RequireBlock(f, root, "blocoAgua", blocks),
            SandBlock: RequireBlock(f, root, "blocoMargem", blocks),
            River: river,
            Stream: stream,
            RiverWidthScale: f.RequirePositive(root, "escalaLarguraRio", "escalaLarguraRio"),
            ShoreIrregularity: f.RequireNumber(root, "irregularidadeMargem", "irregularidadeMargem", 0, 10),
            ShoreScale: f.RequirePositive(root, "escalaIrregularidade", "escalaIrregularidade"),
            LakeIrregularity: f.RequireNumber(root, "lagoIrregularidade", "lagoIrregularidade", 0, 0.9),
            SandRing: f.RequireInt(sand, "largura", "margemAreia.largura", 1),
            SandCoverage: f.RequireNumber(sand, "cobertura", "margemAreia.cobertura", 0, 1),
            SandScale: f.RequirePositive(sand, "escala", "margemAreia.escala"),
            CrossingWidth: f.RequireInt(root, "larguraTravessia", "larguraTravessia", 2),
            PlateauBlock: RequireBlock(f, root, "blocoPlato", blocks),
            RampBlock: RequireBlock(f, root, "blocoRampa", blocks),
            RampWidth: f.RequireInt(root, "larguraRampa", "larguraRampa", 2),
            PointProtection: f.RequireInt(root, "raioProtecaoPontos", "raioProtecaoPontos", 0),
            ExitProtection: f.RequireInt(root, "margemProtecaoSaidas", "margemProtecaoSaidas", 0),
            PassageWidth: f.RequireInt(root, "larguraPassagem", "larguraPassagem", 2),
            Path: path,
            Vegetation: vegetation,
            Bridges: bridges,
            Density: density,
            Finishing: finishing);

        if (blocks.Find(settings.WaterBlock)!.Opaque is false)
        {
            throw new ConfigException(file, $"o campo 'blocoAgua' cita o bloco '{settings.WaterBlock}', que não é opaco; a água vai no 'chao' e precisa desenhar a própria margem.");
        }

        foreach (var (field, name) in new[] { ("blocoMargem", settings.SandBlock), ("blocoPlato", settings.PlateauBlock), ("blocoRampa", settings.RampBlock) })
        {
            var block = blocks.Find(name)!;
            if (block.Opaque || block.Collides)
            {
                throw new ConfigException(file, $"o campo '{field}' cita o bloco '{name}', que é opaco ou bloqueia; o bloco precisa ser transparente e andável.");
            }
        }

        return settings;
    }

    /// <summary>
    /// Lê e valida a configuração de uma zona. Um <c>acabamento</c> na zona
    /// troca o do <c>terreno.json</c> inteiro.
    /// </summary>
    public static ZoneConfig ParseZone(string json, string file, TerrainSettings terrain, TerrainBlocks blocks, WorldObjectCatalog objects, int terrainTileCount = DefaultTerrainTileCount)
    {
        using var document = Parse(json, file);
        var root = document.RootElement;
        var f = new JsonFields(file);
        f.RequireObject(root, "o arquivo");

        var seed = f.RequireInt(root, "semente", "semente", int.MinValue);
        var safe = f.OptionalBool(root, "segura", "segura") ?? false;
        var ambientLight = f.OptionalString(root, "luzAmbiente", "luzAmbiente");
        if (ambientLight is not null && !ZoneColor.TryParseTiled(ambientLight, out _))
        {
            throw new ConfigException(file, $"o campo 'luzAmbiente' é '{ambientLight}', fora do formato de cor do Tiled ('#RRGGBB' ou '#AARRGGBB').");
        }

        var width = f.OptionalInt(root, "largura", "largura", 8) ?? terrain.DefaultWidth;
        var height = f.OptionalInt(root, "altura", "altura", 8) ?? terrain.DefaultHeight;
        if (width > 1024 || height > 1024)
        {
            throw new ConfigException(file, $"os campos 'largura' e 'altura' ({width}×{height}) passam de 1024 tiles.");
        }

        var patches = root.TryGetProperty("manchas", out _)
            ? ReadPatches(f, f.RequireArray(root, "manchas", "manchas"), "manchas", blocks)
            : terrain.Patches;

        var rivers = new List<RiverConfig>();
        var i = 0;
        foreach (var item in f.OptionalArray(root, "rios", "rios"))
        {
            rivers.Add(ReadRiver(f, item, $"rios[{i++}]", terrain, width, height));
        }

        var lakes = new List<LakeConfig>();
        i = 0;
        foreach (var item in f.OptionalArray(root, "lagos", "lagos"))
        {
            var where = $"lagos[{i++}]";
            f.RequireObject(item, where);
            var center = ReadVec(f, item, "centro", $"{where}.centro", width, height);
            var radius = f.RequireNumber(item, "raio", $"{where}.raio", 1, 1000);
            lakes.Add(new LakeConfig(center, radius));
        }

        var plateaus = new List<PlateauConfig>();
        i = 0;
        foreach (var item in f.OptionalArray(root, "platos", "platos"))
        {
            plateaus.Add(ReadPlateau(f, item, $"platos[{i++}]", width, height));
        }

        var exits = new List<ExitConfig>();
        var unnamedExitsPerZone = new Dictionary<string, int>(StringComparer.Ordinal);
        i = 0;
        foreach (var item in f.RequireArray(root, "saidas", "saidas").EnumerateArray())
        {
            exits.Add(ReadExit(f, item, $"saidas[{i++}]", width, height, unnamedExitsPerZone));
        }

        var points = new List<PointConfig>();
        i = 0;
        foreach (var item in f.RequireArray(root, "pontos", "pontos").EnumerateArray())
        {
            var where = $"pontos[{i++}]";
            var point = ReadPoint(f, item, where, width, height);
            var inside = exits.Find(e => point.X >= e.X && point.X < e.X + e.Width && point.Y >= e.Y && point.Y < e.Y + e.Height);
            if (inside is not null)
            {
                throw new ConfigException(file, $"o ponto '{point.Name}' ({where}) no tile ({point.X}, {point.Y}) fica dentro da saída '{inside.Name}'; ponto e saída não podem se sobrepor.");
            }

            points.Add(point);
        }

        if (exits.Count == 0 && !points.Exists(p => p.Type == "entrada"))
        {
            throw new ConfigException(file, "os campos 'saidas' e 'pontos' não têm nenhuma saída nem ponto 'entrada'; o alcance precisa de uma origem.");
        }

        var forests = ReadAreas(f, root, "florestas", width, height);
        var clearings = ReadAreas(f, root, "clareiras", width, height);

        var stamps = new List<StampPlacement>();
        i = 0;
        foreach (var item in f.OptionalArray(root, "carimbos", "carimbos"))
        {
            var where = $"carimbos[{i++}]";
            f.RequireObject(item, where);
            var name = RequireStampName(f, item, $"{where}.arquivo");
            var x = f.RequireInt(item, "x", $"{where}.x", 0, width - 1);
            var y = f.RequireInt(item, "y", $"{where}.y", 0, height - 1);
            var overWater = f.OptionalBool(item, "sobreAgua", $"{where}.sobreAgua") ?? false;
            var onPlateau = f.OptionalBool(item, "sobrePlato", $"{where}.sobrePlato") ?? false;
            stamps.Add(new StampPlacement(name, x, y, overWater, onPlateau));
        }

        var vegetation = root.TryGetProperty("vegetacao", out var veg) && veg.ValueKind != JsonValueKind.Null
            ? ReadVegetation(f, veg, "vegetacao", objects)
            : terrain.Vegetation;
        var bridges = root.TryGetProperty("pontes", out var b) && b.ValueKind != JsonValueKind.Null
            ? ReadBridges(f, f.RequireArray(root, "pontes", "pontes"), "pontes")
            : terrain.Bridges;

        var partyBonus = ReadPartyBonus(f, root);
        var finishing = root.TryGetProperty("acabamento", out var fin) && fin.ValueKind != JsonValueKind.Null
            ? ReadFinishing(f, fin, blocks, objects, terrainTileCount)
            : null;

        return new ZoneConfig(seed, width, height, patches, rivers, lakes, plateaus, exits, points, forests, clearings, stamps, vegetation, bridges, safe, ambientLight, partyBonus, finishing);
    }

    /// <summary>
    /// Lê o <c>acabamento</c> (#225): blocos de material, pisos duros,
    /// detalhes, manchas floridas, borda de clareira e composição.
    /// </summary>
    private static FinishingSettings ReadFinishing(JsonFields f, JsonElement obj, TerrainBlocks blocks, WorldObjectCatalog objects, int tileCount)
    {
        const string Where = "acabamento";
        f.RequireObject(obj, Where);

        var materials = new List<string>();
        var i = 0;
        foreach (var item in f.RequireArray(obj, "blocosMaterial", $"{Where}.blocosMaterial").EnumerateArray())
        {
            var w = $"{Where}.blocosMaterial[{i++}]";
            if (item.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(item.GetString()))
            {
                throw new ConfigException(f.File, $"o campo '{w}' precisa ser um texto (nome de bloco).");
            }

            var name = RequireBlockName(f, item.GetString()!, w, blocks);
            var block = blocks.Find(name)!;
            if (block.Opaque || block.Collides)
            {
                throw new ConfigException(f.File, $"o campo '{w}' cita o bloco '{name}', que é opaco ou bloqueia; os blocos de material são transparentes e andáveis.");
            }

            materials.Add(name);
        }

        var floors = new List<HardFloor>();
        i = 0;
        foreach (var item in f.RequireArray(obj, "pisosDuros", $"{Where}.pisosDuros").EnumerateArray())
        {
            var w = $"{Where}.pisosDuros[{i++}]";
            f.RequireObject(item, w);
            var name = f.RequireString(item, "nome", $"{w}.nome");
            var rows = new List<IReadOnlyList<int>>();
            var r = 0;
            foreach (var row in f.RequireArray(item, "tiles", $"{w}.tiles").EnumerateArray())
            {
                var wr = $"{w}.tiles[{r++}]";
                if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() == 0)
                {
                    throw new ConfigException(f.File, $"o campo '{wr}' precisa ser uma lista não vazia de tiles.");
                }

                var cells = new List<int>();
                var c = 0;
                foreach (var cell in row.EnumerateArray())
                {
                    cells.Add(TileValue(f, cell, $"{wr}[{c++}]", tileCount));
                }

                if (rows.Count > 0 && cells.Count != rows[0].Count)
                {
                    throw new ConfigException(f.File, $"o campo '{wr}' tem {cells.Count} tiles, mas a primeira linha tem {rows[0].Count}; o padrão precisa ser retangular.");
                }

                rows.Add(cells);
            }

            if (rows.Count == 0)
            {
                throw new ConfigException(f.File, $"o campo '{w}.tiles' precisa ter pelo menos uma linha.");
            }

            floors.Add(new HardFloor(name, rows));
        }

        var details = f.RequireProperty(obj, "detalhes", $"{Where}.detalhes");
        f.RequireObject(details, $"{Where}.detalhes");
        var detailTiles = new List<WeightedTile>();
        i = 0;
        foreach (var item in f.RequireArray(details, "tiles", $"{Where}.detalhes.tiles").EnumerateArray())
        {
            var w = $"{Where}.detalhes.tiles[{i++}]";
            f.RequireObject(item, w);
            var tile = TileValue(f, f.RequireProperty(item, "tile", $"{w}.tile"), $"{w}.tile", tileCount);
            detailTiles.Add(new WeightedTile(tile, f.RequireInt(item, "peso", $"{w}.peso", 1, 1000)));
        }

        if (detailTiles.Count == 0)
        {
            throw new ConfigException(f.File, $"o campo '{Where}.detalhes.tiles' precisa ter pelo menos um tile.");
        }

        var detailSettings = new DetailSettings(
            detailTiles,
            f.RequireNumber(details, "densidade", $"{Where}.detalhes.densidade", 0, 1),
            f.RequireNumber(details, "densidadeBeira", $"{Where}.detalhes.densidadeBeira", 0, 1),
            f.RequireNumber(details, "agrupamento", $"{Where}.detalhes.agrupamento", 0, 1),
            f.RequirePositive(details, "escala", $"{Where}.detalhes.escala"));

        var flowers = f.RequireProperty(obj, "manchasFloridas", $"{Where}.manchasFloridas");
        f.RequireObject(flowers, $"{Where}.manchasFloridas");
        var minWidth = f.RequireInt(flowers, "larguraMin", $"{Where}.manchasFloridas.larguraMin", 3, 32);
        var maxWidth = f.RequireInt(flowers, "larguraMax", $"{Where}.manchasFloridas.larguraMax", 3, 32);
        var minHeight = f.RequireInt(flowers, "alturaMin", $"{Where}.manchasFloridas.alturaMin", 3, 32);
        var maxHeight = f.RequireInt(flowers, "alturaMax", $"{Where}.manchasFloridas.alturaMax", 3, 32);
        if (maxWidth < minWidth)
        {
            throw new ConfigException(f.File, $"o campo '{Where}.manchasFloridas.larguraMax' ({maxWidth}) é menor que '{Where}.manchasFloridas.larguraMin' ({minWidth}).");
        }

        if (maxHeight < minHeight)
        {
            throw new ConfigException(f.File, $"o campo '{Where}.manchasFloridas.alturaMax' ({maxHeight}) é menor que '{Where}.manchasFloridas.alturaMin' ({minHeight}).");
        }

        var flowerSettings = new FlowerPatchSettings(
            f.RequireInt(flowers, "tentativas", $"{Where}.manchasFloridas.tentativas", 0, 100000),
            minWidth,
            maxWidth,
            minHeight,
            maxHeight);
        if (flowerSettings.Attempts > 0 && blocks.Find(Finishing.FlowerBlock) is null)
        {
            throw new ConfigException(f.File, $"o campo '{Where}.manchasFloridas.tentativas' é {flowerSettings.Attempts}, mas o bloco '{Finishing.FlowerBlock}' não existe em lpc-terreno-blocos.json.");
        }

        var border = f.RequireProperty(obj, "bordaClareira", $"{Where}.bordaClareira");
        f.RequireObject(border, $"{Where}.bordaClareira");
        var borderSettings = new ClearingBorderSettings(
            f.RequireInt(border, "largura", $"{Where}.bordaClareira.largura", 0, 32),
            f.RequireNumber(border, "densidade", $"{Where}.bordaClareira.densidade", 0, 1));

        var composition = f.RequireProperty(obj, "composicao", $"{Where}.composicao");
        f.RequireObject(composition, $"{Where}.composicao");
        var composed = ReadWeighted(f, f.RequireArray(composition, "objetos", $"{Where}.composicao.objetos"), $"{Where}.composicao.objetos", objects);
        var perStamp = f.RequireInt(composition, "porCarimbo", $"{Where}.composicao.porCarimbo", 0, 32);
        var stampNames = new List<string>();
        i = 0;
        foreach (var item in f.RequireArray(composition, "carimbos", $"{Where}.composicao.carimbos").EnumerateArray())
        {
            var w = $"{Where}.composicao.carimbos[{i++}]";
            var name = item.ValueKind == JsonValueKind.String ? item.GetString() ?? string.Empty : string.Empty;
            if (!IsStampName(name))
            {
                throw new ConfigException(f.File, $"o campo '{w}' precisa ser um nome de carimbo (minúsculas, algarismos e hífen, sem extensão).");
            }

            stampNames.Add(name);
        }

        if (composed.Count == 0 && perStamp > 0 && stampNames.Count > 0)
        {
            throw new ConfigException(f.File, $"o campo '{Where}.composicao.objetos' está vazio, mas há carimbos em '{Where}.composicao.carimbos'.");
        }

        return new FinishingSettings(
            materials,
            floors,
            detailSettings,
            flowerSettings,
            borderSettings,
            new CompositionSettings(composed, perStamp, stampNames));
    }

    /// <summary>Id local de tile do <c>lpc-terreno</c>, dentro do tilecount.</summary>
    private static int TileValue(JsonFields f, JsonElement value, string where, int tileCount)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var tile))
        {
            throw new ConfigException(f.File, $"o campo '{where}' precisa ser um número inteiro (id local de tile).");
        }

        if (tile < 0 || tile >= tileCount)
        {
            throw new ConfigException(f.File, $"o campo '{where}' é {tile}, fora do tileset 'lpc-terreno.tsj' (ids de 0 a {tileCount - 1}).");
        }

        return tile;
    }

    /// <summary>
    /// Bônus de grupo opcional (<c>bonusGrupo</c>): objeto com
    /// <c>experiencia</c> e <c>loot</c>, inteiros de 0 a 500, os dois
    /// obrigatórios; ausente é <c>null</c> (o mapa sai sem as propriedades).
    /// </summary>
    private static ZonePartyBonus? ReadPartyBonus(JsonFields f, JsonElement root)
    {
        if (!root.TryGetProperty("bonusGrupo", out var bonus) || bonus.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        f.RequireObject(bonus, "bonusGrupo");
        return new ZonePartyBonus(
            f.RequireInt(bonus, "experiencia", "bonusGrupo.experiencia", ZonePartyBonus.MinPercent, ZonePartyBonus.MaxPercent),
            f.RequireInt(bonus, "loot", "bonusGrupo.loot", ZonePartyBonus.MinPercent, ZonePartyBonus.MaxPercent));
    }

    /// <summary>
    /// Confere a posição de cada carimbo depois de ler os arquivos: o
    /// retângulo cabe no mapa, não cruza outro carimbo nem uma saída.
    /// </summary>
    /// <exception cref="ConfigException">Posição inválida (cita a configuração e o arquivo do carimbo).</exception>
    public static void CheckStampPlacements(ZoneConfig zone, string file, IReadOnlyDictionary<string, Stamp> stamps)
    {
        var rects = new List<(string Name, int X, int Y, int W, int H)>();
        for (var i = 0; i < zone.Stamps.Count; i++)
        {
            var placement = zone.Stamps[i];
            var stamp = stamps[placement.File];
            var where = $"carimbos[{i}]";
            var label = $"o carimbo '{placement.File}' ({where}, arquivo '{stamp.Path}')";
            if (placement.X + stamp.Width > zone.Width || placement.Y + stamp.Height > zone.Height)
            {
                throw new ConfigException(file, $"{label} tem {stamp.Width}×{stamp.Height} tiles e, em ({placement.X}, {placement.Y}), sai do mapa de {zone.Width}×{zone.Height}.");
            }

            foreach (var exit in zone.Exits)
            {
                if (Overlaps(placement.X, placement.Y, stamp.Width, stamp.Height, exit.X, exit.Y, exit.Width, exit.Height))
                {
                    throw new ConfigException(file, $"{label} em ({placement.X}, {placement.Y}) cruza a saída '{exit.Name}'.");
                }
            }

            foreach (var other in rects)
            {
                if (Overlaps(placement.X, placement.Y, stamp.Width, stamp.Height, other.X, other.Y, other.W, other.H))
                {
                    throw new ConfigException(file, $"{label} em ({placement.X}, {placement.Y}) cruza o carimbo '{other.Name}'.");
                }
            }

            rects.Add((placement.File, placement.X, placement.Y, stamp.Width, stamp.Height));
        }
    }

    /// <summary>Diz se dois retângulos (x, y, largura, altura) se cruzam.</summary>
    public static bool Overlaps(int ax, int ay, int aw, int ah, int bx, int by, int bw, int bh) =>
        ax < bx + bw && bx < ax + aw && ay < by + bh && by < ay + ah;

    private static string RequireStampName(JsonFields f, JsonElement item, string where)
    {
        var name = f.RequireString(item, "arquivo", where);
        if (!IsStampName(name))
        {
            throw new ConfigException(f.File, $"o campo '{where}' é '{name}', fora do formato de nome de carimbo (minúsculas, algarismos e hífen, sem extensão).");
        }

        return name;
    }

    private static bool IsStampName(string name) =>
        name.Length > 0 && name.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    private static PathSettings ReadPath(JsonFields f, JsonElement obj, TerrainBlocks blocks)
    {
        f.RequireObject(obj, "caminho");
        var block = RequireBlockName(f, f.RequireString(obj, "bloco", "caminho.bloco"), "caminho.bloco", blocks);
        if (blocks.Find(block)!.Opaque || blocks.Find(block)!.Collides)
        {
            throw new ConfigException(f.File, $"o campo 'caminho.bloco' cita o bloco '{block}', que é opaco ou bloqueia; o caminho precisa de um bloco transparente e andável.");
        }

        var min = f.RequireInt(obj, "larguraMin", "caminho.larguraMin", 2, 8);
        var max = f.RequireInt(obj, "larguraMax", "caminho.larguraMax", 2, 8);
        if (max < min)
        {
            throw new ConfigException(f.File, $"o campo 'caminho.larguraMax' ({max}) é menor que 'caminho.larguraMin' ({min}).");
        }

        return new PathSettings(
            block,
            min,
            max,
            f.RequirePositive(obj, "escalaLargura", "caminho.escalaLargura"),
            f.RequireNumber(obj, "pesoCurva", "caminho.pesoCurva", 0, 1000),
            f.RequirePositive(obj, "escalaCurva", "caminho.escalaCurva"),
            f.RequireNumber(obj, "custoAgua", "caminho.custoAgua", 0, 100000));
    }

    private static VegetationSettings ReadVegetation(JsonFields f, JsonElement obj, string where, WorldObjectCatalog objects)
    {
        f.RequireObject(obj, where);
        return new VegetationSettings(
            f.RequireInt(obj, "bordaFloresta", $"{where}.bordaFloresta", 0, 100),
            f.RequireNumber(obj, "densidadeFloresta", $"{where}.densidadeFloresta", 0, 1),
            f.RequireNumber(obj, "densidadeCampo", $"{where}.densidadeCampo", 0, 1),
            ReadWeighted(f, f.RequireArray(obj, "objetosFloresta", $"{where}.objetosFloresta"), $"{where}.objetosFloresta", objects),
            ReadWeighted(f, f.RequireArray(obj, "objetosCampo", $"{where}.objetosCampo"), $"{where}.objetosCampo", objects));
    }

    private static List<WeightedObject> ReadWeighted(JsonFields f, JsonElement list, string where, WorldObjectCatalog objects)
    {
        var result = new List<WeightedObject>();
        var i = 0;
        foreach (var item in list.EnumerateArray())
        {
            var w = $"{where}[{i++}]";
            f.RequireObject(item, w);
            var name = f.RequireString(item, "objeto", $"{w}.objeto");
            var problem = objects.ProblemForVegetation(name);
            if (problem is not null)
            {
                throw new ConfigException(f.File, $"o campo '{w}.objeto' cita '{name}', {problem}");
            }

            result.Add(new WeightedObject(name, f.RequireInt(item, "peso", $"{w}.peso", 1, 1000)));
        }

        return result;
    }

    private static List<BridgeConfig> ReadBridges(JsonFields f, JsonElement list, string where)
    {
        var result = new List<BridgeConfig>();
        var i = 0;
        foreach (var item in list.EnumerateArray())
        {
            var w = $"{where}[{i++}]";
            f.RequireObject(item, w);
            var name = RequireStampName(f, item, $"{w}.arquivo");
            var orientation = f.RequireString(item, "orientacao", $"{w}.orientacao");
            if (orientation is not ("horizontal" or "vertical"))
            {
                throw new ConfigException(f.File, $"o campo '{w}.orientacao' é '{orientation}', mas o esperado é 'horizontal' ou 'vertical'.");
            }

            result.Add(new BridgeConfig(name, orientation, f.RequireInt(item, "vao", $"{w}.vao", 1, 100)));
        }

        return result;
    }

    private static DensitySettings ReadDensity(JsonFields f, JsonElement obj, TerrainBlocks blocks)
    {
        f.RequireObject(obj, "densidade");
        var window = f.RequireInt(obj, "janela", "densidade.janela", 4, 1024);
        var block = RequireBlockName(f, f.RequireString(obj, "blocoCorrecao", "densidade.blocoCorrecao"), "densidade.blocoCorrecao", blocks);
        if (blocks.Find(block)!.Opaque || blocks.Find(block)!.Collides)
        {
            throw new ConfigException(f.File, $"o campo 'densidade.blocoCorrecao' cita o bloco '{block}', que é opaco ou bloqueia; a mancha de correção precisa de um bloco transparente e andável.");
        }

        return new DensitySettings(window, block);
    }

    private static List<AreaConfig> ReadAreas(JsonFields f, JsonElement root, string field, int width, int height)
    {
        var result = new List<AreaConfig>();
        var i = 0;
        foreach (var item in f.OptionalArray(root, field, field))
        {
            var where = $"{field}[{i++}]";
            f.RequireObject(item, where);
            if (item.TryGetProperty("retangulo", out var rect))
            {
                var w = $"{where}.retangulo";
                f.RequireObject(rect, w);
                var x = f.RequireInt(rect, "x", $"{w}.x", 0, width - 1);
                var y = f.RequireInt(rect, "y", $"{w}.y", 0, height - 1);
                var rw = f.RequireInt(rect, "largura", $"{w}.largura", 1, width - x);
                var rh = f.RequireInt(rect, "altura", $"{w}.altura", 1, height - y);
                result.Add(new AreaConfig(true, x, y, rw, rh, default, 0, 0));
                continue;
            }

            if (!item.TryGetProperty("centro", out _))
            {
                throw new ConfigException(f.File, $"o campo '{where}' precisa de 'retangulo' ou de 'centro' e 'raios'.");
            }

            var center = ReadVec(f, item, "centro", $"{where}.centro", width, height);
            var radii = f.RequireArray(item, "raios", $"{where}.raios");
            if (radii.GetArrayLength() != 2)
            {
                throw new ConfigException(f.File, $"o campo '{where}.raios' precisa ter 2 números (raio em x e em y).");
            }

            var rx = f.NumberValue(radii[0], $"{where}.raios[0]", 1, 1000);
            var ry = f.NumberValue(radii[1], $"{where}.raios[1]", 1, 1000);
            result.Add(new AreaConfig(false, 0, 0, 0, 0, center, rx, ry));
        }

        return result;
    }

    private static JsonDocument Parse(string json, string file)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new ConfigException(file, $"JSON inválido: {ex.Message}");
        }
    }

    private static string RequireBlock(JsonFields f, JsonElement obj, string field, TerrainBlocks blocks) =>
        RequireBlockName(f, f.RequireString(obj, field, field), field, blocks);

    private static string RequireBlockName(JsonFields f, string name, string field, TerrainBlocks blocks)
    {
        if (blocks.Find(name) is null)
        {
            throw new ConfigException(f.File, $"o campo '{field}' cita o bloco '{name}', que não existe em lpc-terreno-blocos.json.");
        }

        return name;
    }

    private static WidthRange ReadRange(JsonFields f, JsonElement obj, string where, double min)
    {
        f.RequireObject(obj, where);
        var low = f.RequireNumber(obj, "larguraMin", $"{where}.larguraMin", min, 100);
        var high = f.RequireNumber(obj, "larguraMax", $"{where}.larguraMax", min, 100);
        if (high < low)
        {
            throw new ConfigException(f.File, $"o campo '{where}.larguraMax' ({Fmt(high)}) é menor que '{where}.larguraMin' ({Fmt(low)}).");
        }

        return new WidthRange(low, high);
    }

    private static List<PatchSettings> ReadPatches(JsonFields f, JsonElement list, string where, TerrainBlocks blocks)
    {
        var patches = new List<PatchSettings>();
        var i = 0;
        foreach (var item in list.EnumerateArray())
        {
            var w = $"{where}[{i++}]";
            f.RequireObject(item, w);
            var block = RequireBlockName(f, f.RequireString(item, "bloco", $"{w}.bloco"), $"{w}.bloco", blocks);
            if (blocks.Find(block)!.Opaque || blocks.Find(block)!.Collides)
            {
                throw new ConfigException(f.File, $"o campo '{w}.bloco' cita o bloco '{block}', que é opaco ou bloqueia; manchas usam blocos transparentes e andáveis.");
            }

            patches.Add(new PatchSettings(
                block,
                f.RequirePositive(item, "escala", $"{w}.escala"),
                f.RequireNumber(item, "cobertura", $"{w}.cobertura", 0, 1)));
        }

        return patches;
    }

    private static RiverConfig ReadRiver(JsonFields f, JsonElement item, string where, TerrainSettings terrain, int width, int height)
    {
        f.RequireObject(item, where);
        var kind = f.OptionalString(item, "tipo", $"{where}.tipo") ?? "rio";
        if (kind is not ("rio" or "riacho"))
        {
            throw new ConfigException(f.File, $"o campo '{where}.tipo' é '{kind}', mas o esperado é 'rio' ou 'riacho'.");
        }

        var list = f.RequireArray(item, "pontos", $"{where}.pontos");
        var points = new List<Vec>();
        var j = 0;
        foreach (var p in list.EnumerateArray())
        {
            points.Add(ReadVecValue(f, p, $"{where}.pontos[{j++}]", -width, -height, 2 * width, 2 * height));
        }

        if (points.Count < 2)
        {
            throw new ConfigException(f.File, $"o campo '{where}.pontos' tem {points.Count} ponto(s), mas o rio precisa de pelo menos 2.");
        }

        var defaults = kind == "rio" ? terrain.River : terrain.Stream;
        var low = f.OptionalNumber(item, "larguraMin", $"{where}.larguraMin", 1, 100) ?? defaults.Min;
        var high = f.OptionalNumber(item, "larguraMax", $"{where}.larguraMax", 1, 100) ?? defaults.Max;
        if (high < low)
        {
            throw new ConfigException(f.File, $"o campo '{where}.larguraMax' ({Fmt(high)}) é menor que a largura mínima ({Fmt(low)}).");
        }

        var crossings = new List<CrossingConfig>();
        j = 0;
        foreach (var c in f.OptionalArray(item, "travessias", $"{where}.travessias"))
        {
            var w = $"{where}.travessias[{j++}]";
            f.RequireObject(c, w);
            var point = ReadVec(f, c, "ponto", $"{w}.ponto", width, height);
            var crossingWidth = f.OptionalInt(c, "largura", $"{w}.largura", 2) ?? terrain.CrossingWidth;
            crossings.Add(new CrossingConfig(point, crossingWidth));
        }

        return new RiverConfig(kind, points, new WidthRange(low, high), crossings);
    }

    private static PlateauConfig ReadPlateau(JsonFields f, JsonElement item, string where, int width, int height)
    {
        f.RequireObject(item, where);
        var ramps = new List<RampConfig>();
        var j = 0;
        foreach (var r in f.OptionalArray(item, "rampas", $"{where}.rampas"))
        {
            var w = $"{where}.rampas[{j++}]";
            f.RequireObject(r, w);
            var side = f.RequireString(r, "lado", $"{w}.lado");
            if (Array.IndexOf(Sides, side) < 0)
            {
                throw new ConfigException(f.File, $"o campo '{w}.lado' é '{side}', mas o esperado é 'norte', 'sul', 'leste' ou 'oeste'.");
            }

            var limit = side is "norte" or "sul" ? width - 1 : height - 1;
            ramps.Add(new RampConfig(side, f.OptionalInt(r, "posicao", $"{w}.posicao", 0, limit)));
        }

        if (item.TryGetProperty("retangulo", out var rect))
        {
            var w = $"{where}.retangulo";
            f.RequireObject(rect, w);
            var x = f.RequireInt(rect, "x", $"{w}.x", 0, width - 1);
            var y = f.RequireInt(rect, "y", $"{w}.y", 0, height - 1);
            var rw = f.RequireInt(rect, "largura", $"{w}.largura", 6, width - x);
            var rh = f.RequireInt(rect, "altura", $"{w}.altura", 6, height - y);
            return new PlateauConfig(true, x, y, rw, rh, default, 0, 0, ramps);
        }

        if (!item.TryGetProperty("centro", out _))
        {
            throw new ConfigException(f.File, $"o campo '{where}' precisa de 'retangulo' ou de 'centro' e 'raios'.");
        }

        var center = ReadVec(f, item, "centro", $"{where}.centro", width, height);
        var radii = f.RequireArray(item, "raios", $"{where}.raios");
        if (radii.GetArrayLength() != 2)
        {
            throw new ConfigException(f.File, $"o campo '{where}.raios' precisa ter 2 números (raio em x e em y).");
        }

        var rx = f.NumberValue(radii[0], $"{where}.raios[0]", 3, 1000);
        var ry = f.NumberValue(radii[1], $"{where}.raios[1]", 3, 1000);
        return new PlateauConfig(false, 0, 0, 0, 0, center, rx, ry, ramps);
    }

    private static ExitConfig ReadExit(
        JsonFields f,
        JsonElement item,
        string where,
        int width,
        int height,
        Dictionary<string, int> unnamedPerZone)
    {
        f.RequireObject(item, where);
        var x = f.RequireInt(item, "x", $"{where}.x", 0, width - 1);
        var y = f.RequireInt(item, "y", $"{where}.y", 0, height - 1);
        var w = f.RequireInt(item, "largura", $"{where}.largura", 1, width - x);
        var h = f.RequireInt(item, "altura", $"{where}.altura", 1, height - y);
        var zone = f.RequireString(item, "destino_zona", $"{where}.destino_zona");
        if (!ZoneAssets.IsValidZoneId(zone))
        {
            throw new ConfigException(f.File, $"o campo '{where}.destino_zona' é '{zone}', fora do formato de id de zona (minúsculas, algarismos e hífen).");
        }

        var dx = f.RequireInt(item, "destino_x", $"{where}.destino_x", 0);
        var dy = f.RequireInt(item, "destino_y", $"{where}.destino_y", 0);
        var reserved = f.OptionalBool(item, "reservada", $"{where}.reservada") ?? false;
        var name = f.OptionalString(item, "nome", $"{where}.nome");
        if (name is null)
        {
            // Sem nome: a primeira saída para o destino fica saida_<destino>; as
            // seguintes sem nome para o mesmo destino, saida_<destino>_2, _3...
            // na ordem do arquivo. Saídas com nome não entram na contagem.
            var count = unnamedPerZone.GetValueOrDefault(zone) + 1;
            unnamedPerZone[zone] = count;
            name = count == 1 ? $"saida_{zone}" : $"saida_{zone}_{count}";
        }

        return new ExitConfig(name, x, y, w, h, zone, dx, dy, reserved);
    }

    private static PointConfig ReadPoint(JsonFields f, JsonElement item, string where, int width, int height)
    {
        f.RequireObject(item, where);
        var type = f.RequireString(item, "tipo", $"{where}.tipo");
        var name = f.OptionalString(item, "nome", $"{where}.nome");
        if (type == TmjZoneReader.LightPointType)
        {
            throw new ConfigException(
                f.File,
                $"o ponto {(name is null ? string.Empty : $"'{name}' ")}({where}) tem 'tipo' igual a 'luz'; o gerador v2 não grava luzes nesta parte (iluminação é das issues de zona refeita).");
        }

        if (!PointTypes.Contains(type))
        {
            throw new ConfigException(f.File, $"o campo '{where}.tipo' é '{type}', mas o esperado é 'entrada', 'renascimento', 'monstro', 'npc', 'local' ou 'coleta'.");
        }

        var x = f.RequireInt(item, "x", $"{where}.x", 0, width - 1);
        var y = f.RequireInt(item, "y", $"{where}.y", 0, height - 1);
        var id = f.OptionalString(item, "id", $"{where}.id");
        if (id is null && type is "monstro" or "npc" or "local" or "coleta")
        {
            throw new ConfigException(f.File, $"falta o campo '{where}.id' (obrigatório em pontos '{type}').");
        }

        var quantity = f.OptionalInt(item, "quantidade", $"{where}.quantidade", 1);
        var radius = f.OptionalInt(item, "raio", $"{where}.raio", 0);
        var level = f.OptionalInt(item, "nivel", $"{where}.nivel", 1);
        var respawn = f.OptionalInt(item, "reaparecimento", $"{where}.reaparecimento", 1);
        if (type == "coleta" && respawn is null)
        {
            throw new ConfigException(f.File, $"falta o campo '{where}.reaparecimento' (obrigatório em pontos 'coleta', em segundos).");
        }

        return new PointConfig(name ?? id ?? type, type, id, x, y, quantity, radius, level, respawn);
    }

    private static Vec ReadVec(JsonFields f, JsonElement obj, string field, string where, int width, int height) =>
        ReadVecValue(f, f.RequireProperty(obj, field, where), where, 0, 0, width, height);

    private static Vec ReadVecValue(JsonFields f, JsonElement value, string where, double minX, double minY, double maxX, double maxY)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 2)
        {
            throw new ConfigException(f.File, $"o campo '{where}' precisa ser uma lista [x, y] em tiles.");
        }

        var x = f.NumberValue(value[0], $"{where}[0]", minX, maxX);
        var y = f.NumberValue(value[1], $"{where}[1]", minY, maxY);
        return new Vec(x, y);
    }

    private static string Fmt(double value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Leitura de campos JSON com erros que citam o arquivo e o campo.</summary>
public sealed class JsonFields
{
    /// <summary>Cria o leitor para o arquivo.</summary>
    public JsonFields(string file)
    {
        File = file;
    }

    /// <summary>Arquivo citado nas mensagens.</summary>
    public string File { get; }

    /// <summary>Exige que o valor seja objeto.</summary>
    public void RequireObject(JsonElement value, string where)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw Error($"o campo '{where}' precisa ser um objeto JSON.");
        }
    }

    /// <summary>Exige o campo.</summary>
    public JsonElement RequireProperty(JsonElement obj, string field, string where)
    {
        if (!obj.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            throw Error($"falta o campo '{where}'.");
        }

        return value;
    }

    /// <summary>Exige uma lista.</summary>
    public JsonElement RequireArray(JsonElement obj, string field, string where)
    {
        var value = RequireProperty(obj, field, where);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw Error($"o campo '{where}' precisa ser uma lista.");
        }

        return value;
    }

    /// <summary>Lista opcional; ausente é vazia.</summary>
    public IEnumerable<JsonElement> OptionalArray(JsonElement obj, string field, string where)
    {
        if (!obj.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return Array.Empty<JsonElement>();
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            throw Error($"o campo '{where}' precisa ser uma lista.");
        }

        return value.EnumerateArray().ToList();
    }

    /// <summary>Exige um texto não vazio.</summary>
    public string RequireString(JsonElement obj, string field, string where) =>
        OptionalString(obj, field, where) ?? throw Error($"falta o campo '{where}' (texto não vazio).");

    /// <summary>Texto opcional; ausente ou vazio é <c>null</c>.</summary>
    public string? OptionalString(JsonElement obj, string field, string where)
    {
        if (!obj.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw Error($"o campo '{where}' precisa ser um texto.");
        }

        var text = value.GetString()!;
        return text.Length == 0 ? null : text;
    }

    /// <summary>Exige um valor booleano.</summary>
    public bool RequireBool(JsonElement obj, string field, string where) =>
        OptionalBool(obj, field, where) ?? throw Error($"falta o campo '{where}' (true ou false).");

    /// <summary>Booleano opcional.</summary>
    public bool? OptionalBool(JsonElement obj, string field, string where)
    {
        if (!obj.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw Error($"o campo '{where}' precisa ser true ou false."),
        };
    }

    /// <summary>Exige um inteiro dentro dos limites.</summary>
    public int RequireInt(JsonElement obj, string field, string where, int min, int max = int.MaxValue) =>
        OptionalInt(obj, field, where, min, max) ?? throw Error($"falta o campo '{where}' (número inteiro).");

    /// <summary>Inteiro opcional dentro dos limites.</summary>
    public int? OptionalInt(JsonElement obj, string field, string where, int min, int max = int.MaxValue)
    {
        if (!obj.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number))
        {
            throw Error($"o campo '{where}' precisa ser um número inteiro.");
        }

        if (number < min || number > max)
        {
            throw Error($"o campo '{where}' é {number}, fora do intervalo aceito ({Range(min, max)}).");
        }

        return number;
    }

    /// <summary>Exige uma lista de inteiros não negativos, com pelo menos <paramref name="minCount"/> itens.</summary>
    public IReadOnlyList<int> RequireIntList(JsonElement obj, string field, string where, int minCount)
    {
        var list = RequireArray(obj, field, where);
        var result = new List<int>();
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out var number) || number < 0)
            {
                throw Error($"o campo '{where}' precisa ser uma lista de inteiros não negativos.");
            }

            result.Add(number);
        }

        if (result.Count < minCount)
        {
            throw Error($"o campo '{where}' precisa ter pelo menos {minCount} item(ns).");
        }

        return result;
    }

    /// <summary>Exige um número maior que zero.</summary>
    public double RequirePositive(JsonElement obj, string field, string where)
    {
        var value = RequireNumber(obj, field, where, 0, 1e6);
        if (value <= 0)
        {
            throw Error($"o campo '{where}' precisa ser maior que zero.");
        }

        return value;
    }

    /// <summary>Exige um número dentro dos limites.</summary>
    public double RequireNumber(JsonElement obj, string field, string where, double min, double max) =>
        OptionalNumber(obj, field, where, min, max) ?? throw Error($"falta o campo '{where}' (número).");

    /// <summary>Número opcional dentro dos limites.</summary>
    public double? OptionalNumber(JsonElement obj, string field, string where, double min, double max)
    {
        if (!obj.TryGetProperty(field, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return NumberValue(value, where, min, max);
    }

    /// <summary>Lê um valor numérico dentro dos limites.</summary>
    public double NumberValue(JsonElement value, string where, double min, double max)
    {
        if (value.ValueKind != JsonValueKind.Number)
        {
            throw Error($"o campo '{where}' precisa ser um número.");
        }

        var number = value.GetDouble();
        if (double.IsNaN(number) || number < min || number > max)
        {
            throw Error($"o campo '{where}' é {value.GetRawText()}, fora do intervalo aceito ({Range(min, max)}).");
        }

        return number;
    }

    private static string Range(double min, double max) =>
        max >= int.MaxValue
            ? $"a partir de {min.ToString(CultureInfo.InvariantCulture)}"
            : $"de {min.ToString(CultureInfo.InvariantCulture)} a {max.ToString(CultureInfo.InvariantCulture)}";

    private ConfigException Error(string problem) => new(File, problem);
}
