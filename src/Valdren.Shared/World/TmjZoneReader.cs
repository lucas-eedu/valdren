using System.Globalization;
using System.Text.Json;
using Valdren.Shared.Data;

namespace Valdren.Shared.World;

/// <summary>
/// Leitor próprio de zonas salvas pelo Tiled no formato <c>.tmj</c> (JSON), usado
/// pelo servidor e pelo cliente. Transforma o mapa na grade da zona, na lista de
/// saídas, na lista de pontos, nas camadas desenháveis (<c>chao</c> e
/// <c>decoracao</c>, mais as opcionais <c>chao_2</c>, <c>objetos</c> e
/// <c>acima</c>), na lista de tilesets externos e na iluminação (propriedade
/// <c>luz_ambiente</c> e pontos <c>tipo = luz</c>), e recusa com <see cref="ZoneFormatException"/>
/// qualquer mapa fora do formato aceito (ver <c>docs/tecnico/formato-de-zona.md</c>).
/// Não lê os tilesets: a colisão pela propriedade <c>colide</c> dos tiles é
/// somada depois por <see cref="ZoneCollision"/>.
/// </summary>
public static class TmjZoneReader
{
    /// <summary>Tamanho do tile, em pixels, na largura e na altura.</summary>
    public const int TileSize = 32;

    /// <summary>Nome da camada de tiles do chão.</summary>
    public const string GroundLayer = "chao";

    /// <summary>Nome da camada de tiles de decoração.</summary>
    public const string DecorationLayer = "decoracao";

    /// <summary>Nome da camada opcional de tiles do segundo chão (transições), desenhada sobre <c>chao</c>.</summary>
    public const string Ground2Layer = "chao_2";

    /// <summary>Nome da camada opcional de tiles de objetos, desenhada com ordenação por profundidade.</summary>
    public const string ObjectsLayer = "objetos";

    /// <summary>Nome da camada opcional de tiles desenhada acima dos personagens.</summary>
    public const string AboveLayer = "acima";

    /// <summary>Nome da camada de tiles de colisão: tile diferente de zero bloqueia.</summary>
    public const string CollisionLayer = "colisao";

    /// <summary>Nome da camada de objetos com as saídas da zona.</summary>
    public const string ExitsLayer = "saidas";

    /// <summary>Nome da camada de objetos com os pontos da zona.</summary>
    public const string PointsLayer = "pontos";

    /// <summary>
    /// Propriedade do mapa que marca a zona como segura, sem combate (tipo
    /// <c>bool</c> no Tiled; ausente é <c>false</c>).
    /// </summary>
    public const string SafeProperty = "segura";

    /// <summary>
    /// Propriedade dos pontos <c>monstro</c> com quantos monstros o ponto
    /// mantém (tipo <c>int</c>, ≥ 1; ausente é 1).
    /// </summary>
    public const string QuantityProperty = "quantidade";

    /// <summary>
    /// Propriedade dos pontos <c>monstro</c> com o raio de surgimento, e dos
    /// pontos <c>local</c> com o raio de chegada, em tiles (tipo <c>int</c>,
    /// ≥ 0; ausente é 0).
    /// </summary>
    public const string RadiusProperty = "raio";

    /// <summary>
    /// Propriedade obrigatória dos pontos <c>coleta</c> com o tempo de
    /// reaparecimento do item, em segundos (tipo <c>int</c>, ≥ 1).
    /// </summary>
    public const string RespawnProperty = "reaparecimento";

    /// <summary>
    /// Propriedade dos pontos <c>monstro</c> com o nível dos monstros (tipo
    /// <c>int</c>, ≥ 1; ausente é o menor nível da faixa do monstro).
    /// </summary>
    public const string LevelProperty = "nivel";

    /// <summary>
    /// Propriedade do mapa com a cor da luz ambiente (tipo <c>color</c> no
    /// Tiled; ausente ou vazia é luz de dia, sem escurecimento).
    /// </summary>
    public const string AmbientLightProperty = "luz_ambiente";

    /// <summary>
    /// Propriedade do mapa com o bônus de grupo na experiência, em pontos
    /// percentuais (tipo <c>int</c>, de 0 a 500; ausente é 0). Ver <see cref="ZoneMap.PartyBonus"/>.
    /// </summary>
    public const string PartyBonusExperienceProperty = "bonus_grupo_xp";

    /// <summary>
    /// Propriedade do mapa com o bônus de grupo na chance de loot, em
    /// porcentagem (tipo <c>int</c>, de 0 a 500; ausente é 0). Ver <see cref="ZoneMap.PartyBonus"/>.
    /// </summary>
    public const string PartyBonusLootProperty = "bonus_grupo_loot";

    /// <summary>
    /// Valor de <c>tipo</c> dos pontos que são fontes de luz. Esses pontos vão
    /// para <see cref="ZoneMap.Lights"/>, não para <see cref="ZoneMap.Points"/>.
    /// </summary>
    public const string LightPointType = "luz";

    /// <summary>
    /// Propriedade dos pontos <c>luz</c> com a cor da luz (tipo <c>color</c>;
    /// ausente ou vazia é <see cref="ZoneLights.DefaultColor"/>).
    /// </summary>
    public const string ColorProperty = "cor";

    private const string TileLayerType = "tilelayer";
    private const string ObjectGroupType = "objectgroup";
    private const string CsvHint = "compressão/codificação não aceita; salve a camada como CSV no Tiled";

    private static readonly string[] TileLayers = { GroundLayer, DecorationLayer, CollisionLayer };
    private static readonly string[] OptionalTileLayers = { Ground2Layer, ObjectsLayer, AboveLayer };
    private static readonly string[] ObjectLayers = { ExitsLayer, PointsLayer };

    /// <summary>Lê o arquivo <c>.tmj</c> do caminho informado.</summary>
    /// <param name="path">Caminho do arquivo; também vai nas mensagens de erro.</param>
    /// <returns>A zona lida.</returns>
    /// <exception cref="ZoneFormatException">O conteúdo está fora do formato aceito.</exception>
    public static ZoneMap ReadFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var json = File.ReadAllText(path);
        return Read(json, path);
    }

    /// <summary>Lê o texto JSON de um mapa <c>.tmj</c>.</summary>
    /// <param name="json">Conteúdo do arquivo.</param>
    /// <param name="sourceName">Nome do arquivo, citado nas mensagens de erro.</param>
    /// <returns>A zona lida.</returns>
    /// <exception cref="ZoneFormatException">O conteúdo está fora do formato aceito.</exception>
    public static ZoneMap Read(string json, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(sourceName);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new ZoneFormatException(sourceName, $"JSON inválido: {ex.Message}", ex);
        }

        using (document)
        {
            return new Parser(sourceName).ReadMap(document.RootElement);
        }
    }

    private sealed class Parser
    {
        private readonly string _source;
        private int _width;
        private int _height;

        public Parser(string source)
        {
            _source = source;
        }

        public ZoneMap ReadMap(JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Error("o conteúdo precisa ser um objeto JSON de mapa do Tiled.");
            }

            var orientation = RequireString(root, "orientation", "no mapa");
            if (orientation != "orthogonal")
            {
                throw Error($"o campo 'orientation' do mapa é '{orientation}', mas o esperado é 'orthogonal'.");
            }

            var infinite = Require(root, "infinite", "no mapa");
            if (infinite.ValueKind != JsonValueKind.False)
            {
                throw Error($"o campo 'infinite' do mapa é {Describe(infinite)}, mas o esperado é false (mapa finito).");
            }

            RequireTileSize(root, "tilewidth");
            RequireTileSize(root, "tileheight");

            _width = RequireInt(root, "width", "no mapa");
            _height = RequireInt(root, "height", "no mapa");
            if (_width <= 0 || _height <= 0)
            {
                throw Error($"o mapa tem {_width}×{_height} tiles, mas a largura e a altura precisam ser maiores que zero.");
            }

            var layers = FindLayers(root);

            foreach (var name in TileLayers)
            {
                RequireType(layers, name, TileLayerType, "camada de tiles");
            }

            foreach (var name in ObjectLayers)
            {
                RequireType(layers, name, ObjectGroupType, "camada de objetos");
            }

            var ground = ZoneTileLayer.FromGids(_width, _height, ReadTiles(layers[GroundLayer], GroundLayer));
            var decoration = ZoneTileLayer.FromGids(_width, _height, ReadTiles(layers[DecorationLayer], DecorationLayer));
            var collision = ReadTiles(layers[CollisionLayer], CollisionLayer);
            var ground2 = OptionalTileLayer(layers, Ground2Layer);
            var objects = OptionalTileLayer(layers, ObjectsLayer);
            var above = OptionalTileLayer(layers, AboveLayer);

            var blocked = new bool[collision.Length];
            for (var i = 0; i < collision.Length; i++)
            {
                blocked[i] = collision[i] != 0;
            }

            var grid = ZoneGrid.FromBlocked(_width, _height, blocked);
            var exits = ReadExits(layers[ExitsLayer]);
            var lights = new List<ZoneLight>();
            var points = ReadPoints(layers[PointsLayer], lights);
            var tilesets = ReadTilesets(root);
            var mapProperties = PropertiesOf(root, "o mapa");
            var isSafe = OptionalBoolProperty(mapProperties, SafeProperty, "o mapa") ?? false;
            var ambient = OptionalColorProperty(mapProperties, AmbientLightProperty, "o mapa");
            var partyBonus = new ZonePartyBonus(
                PartyBonusProperty(mapProperties, PartyBonusExperienceProperty),
                PartyBonusProperty(mapProperties, PartyBonusLootProperty));

            return new ZoneMap(
                grid, exits, points, ground, decoration, tilesets, isSafe, ground2, objects, above, ambient, lights, partyBonus);
        }

        /// <summary>Propriedade de bônus de grupo do mapa: inteiro de 0 a 500; ausente é 0.</summary>
        private int PartyBonusProperty(Dictionary<string, JsonElement> properties, string name)
        {
            var value = OptionalIntProperty(properties, name, "o mapa", ZonePartyBonus.MinPercent) ?? 0;
            if (value > ZonePartyBonus.MaxPercent)
            {
                throw Error(
                    $"o mapa tem a propriedade '{name}' igual a {value}, mas o esperado é um inteiro de {ZonePartyBonus.MinPercent} a {ZonePartyBonus.MaxPercent}.");
            }

            return value;
        }

        /// <summary>
        /// Camada de tiles opcional: <c>null</c> se não existir; se existir,
        /// segue as regras das obrigatórias (tipo, tamanho e CSV).
        /// </summary>
        private ZoneTileLayer? OptionalTileLayer(Dictionary<string, JsonElement> layers, string name)
        {
            if (!layers.ContainsKey(name))
            {
                return null;
            }

            RequireType(layers, name, TileLayerType, "camada de tiles");
            return ZoneTileLayer.FromGids(_width, _height, ReadTiles(layers[name], name));
        }

        private bool? OptionalBoolProperty(Dictionary<string, JsonElement> properties, string name, string label)
        {
            if (!properties.TryGetValue(name, out var property))
            {
                return null;
            }

            if (!property.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || type.GetString() != "bool")
            {
                var actual = property.TryGetProperty("type", out var t) ? Describe(t) : "(sem tipo)";
                throw Error($"{label} tem a propriedade '{name}' do tipo {actual}, mas o esperado é 'bool'.");
            }

            if (!property.TryGetProperty("value", out var value)
                || value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                var actual = property.TryGetProperty("value", out var v) ? Describe(v) : "(sem valor)";
                throw Error($"{label} tem a propriedade '{name}' igual a {actual}, mas o esperado é true ou false.");
            }

            return value.ValueKind == JsonValueKind.True;
        }

        /// <summary>
        /// Propriedade de cor opcional (tipo <c>color</c> no Tiled, valor
        /// <c>#RRGGBB</c> ou <c>#AARRGGBB</c>); ausente ou com valor vazio
        /// (cor "não definida" no Tiled) é <c>null</c>.
        /// </summary>
        private ZoneColor? OptionalColorProperty(Dictionary<string, JsonElement> properties, string name, string label)
        {
            if (!properties.TryGetValue(name, out var property))
            {
                return null;
            }

            if (!property.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || type.GetString() != "color")
            {
                var actual = property.TryGetProperty("type", out var t) ? Describe(t) : "(sem tipo)";
                throw Error($"{label} tem a propriedade '{name}' do tipo {actual}, mas o esperado é 'color'.");
            }

            if (!property.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.String)
            {
                var actual = property.TryGetProperty("value", out var v) ? Describe(v) : "(sem valor)";
                throw Error($"{label} tem a propriedade '{name}' igual a {actual}, mas o esperado é uma cor '#RRGGBB' ou '#AARRGGBB'.");
            }

            var text = value.GetString()!;
            if (text.Length == 0)
            {
                return null;
            }

            if (!ZoneColor.TryParseTiled(text, out var color))
            {
                throw Error($"{label} tem a propriedade '{name}' igual a '{text}', mas o esperado é uma cor '#RRGGBB' ou '#AARRGGBB' em hexadecimal.");
            }

            return color;
        }

        private List<ZoneTilesetRef> ReadTilesets(JsonElement root)
        {
            var tilesets = new List<ZoneTilesetRef>();
            if (!root.TryGetProperty("tilesets", out var list) || list.ValueKind == JsonValueKind.Null)
            {
                return tilesets;
            }

            if (list.ValueKind != JsonValueKind.Array)
            {
                throw Error("o campo 'tilesets' do mapa precisa ser uma lista.");
            }

            var index = 0;
            foreach (var item in list.EnumerateArray())
            {
                var label = $"o tileset {index} da lista 'tilesets'";
                if (item.ValueKind != JsonValueKind.Object)
                {
                    throw Error($"{label} é {Describe(item)}, mas o esperado é um objeto.");
                }

                if (!item.TryGetProperty("firstgid", out var firstGidElement)
                    || firstGidElement.ValueKind != JsonValueKind.Number
                    || !firstGidElement.TryGetInt32(out var firstGid)
                    || firstGid <= 0)
                {
                    var actual = item.TryGetProperty("firstgid", out var f) ? Describe(f) : "(ausente)";
                    throw Error($"{label} tem 'firstgid' igual a {actual}, mas o esperado é um inteiro maior que zero.");
                }

                if (!item.TryGetProperty("source", out var sourceElement))
                {
                    throw Error($"{label} está embutido no mapa (sem 'source'); use um tileset externo .tsj (no Tiled, exporte o tileset em JSON).");
                }

                if (sourceElement.ValueKind != JsonValueKind.String || sourceElement.GetString()!.Length == 0)
                {
                    throw Error($"{label} tem 'source' igual a {Describe(sourceElement)}, mas o esperado é o caminho (texto não vazio) de um tileset externo .tsj.");
                }

                if (tilesets.Exists(t => t.FirstGid == firstGid))
                {
                    throw Error($"{label} repete o 'firstgid' {firstGid}; cada tileset precisa de um 'firstgid' diferente.");
                }

                tilesets.Add(new ZoneTilesetRef(firstGid, sourceElement.GetString()!));
                index++;
            }

            return tilesets;
        }

        private void RequireTileSize(JsonElement root, string field)
        {
            var value = Require(root, field, "no mapa");
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var size) || size != TileSize)
            {
                throw Error($"o campo '{field}' do mapa é {Describe(value)}, mas o esperado é {TileSize}.");
            }
        }

        private Dictionary<string, JsonElement> FindLayers(JsonElement root)
        {
            var layers = Require(root, "layers", "no mapa");
            if (layers.ValueKind != JsonValueKind.Array)
            {
                throw Error("o campo 'layers' do mapa precisa ser uma lista de camadas.");
            }

            var found = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var layer in layers.EnumerateArray())
            {
                if (layer.ValueKind != JsonValueKind.Object
                    || !layer.TryGetProperty("name", out var nameElement)
                    || nameElement.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var name = nameElement.GetString()!;
                if (Array.IndexOf(TileLayers, name) < 0
                    && Array.IndexOf(OptionalTileLayers, name) < 0
                    && Array.IndexOf(ObjectLayers, name) < 0)
                {
                    continue;
                }

                if (found.ContainsKey(name))
                {
                    throw Error($"a camada '{name}' aparece mais de uma vez; cada camada precisa ter nome único.");
                }

                found[name] = layer;
            }

            return found;
        }

        private void RequireType(Dictionary<string, JsonElement> layers, string name, string type, string description)
        {
            if (!layers.TryGetValue(name, out var layer))
            {
                throw Error($"falta a camada '{name}' ({description}, tipo '{type}' no Tiled), no nível de cima das camadas.");
            }

            var actual = layer.TryGetProperty("type", out var typeElement) && typeElement.ValueKind == JsonValueKind.String
                ? typeElement.GetString()
                : null;
            if (actual != type)
            {
                throw Error($"a camada '{name}' é do tipo '{actual ?? "(sem tipo)"}', mas o esperado é '{type}'.");
            }
        }

        private uint[] ReadTiles(JsonElement layer, string name)
        {
            if (layer.TryGetProperty("encoding", out var encoding)
                && !(encoding.ValueKind == JsonValueKind.String && encoding.GetString() == "csv"))
            {
                throw Error($"a camada '{name}' usa a codificação {Describe(encoding)}: {CsvHint}.");
            }

            if (layer.TryGetProperty("compression", out var compression)
                && compression.ValueKind != JsonValueKind.Null
                && !(compression.ValueKind == JsonValueKind.String && compression.GetString()!.Length == 0))
            {
                throw Error($"a camada '{name}' usa a compressão {Describe(compression)}: {CsvHint}.");
            }

            var data = Require(layer, "data", $"na camada '{name}'");
            if (data.ValueKind != JsonValueKind.Array)
            {
                throw Error($"o campo 'data' da camada '{name}' não é uma lista de tiles: {CsvHint}.");
            }

            var layerWidth = RequireInt(layer, "width", $"na camada '{name}'");
            var layerHeight = RequireInt(layer, "height", $"na camada '{name}'");
            if (layerWidth != _width || layerHeight != _height)
            {
                throw Error($"a camada '{name}' tem {layerWidth}×{layerHeight} tiles, mas o mapa tem {_width}×{_height}.");
            }

            var expected = (long)_width * _height;
            var count = data.GetArrayLength();
            if (count != expected)
            {
                throw Error($"a camada '{name}' tem {count} tiles em 'data', mas o mapa {_width}×{_height} precisa de {expected}.");
            }

            var tiles = new uint[count];
            var index = 0;
            foreach (var tile in data.EnumerateArray())
            {
                if (tile.ValueKind != JsonValueKind.Number || !tile.TryGetUInt32(out var gid))
                {
                    throw Error($"o tile {index} da camada '{name}' é {Describe(tile)}, mas o esperado é um número inteiro não negativo.");
                }

                tiles[index++] = gid;
            }

            return tiles;
        }

        private List<ZoneExit> ReadExits(JsonElement layer)
        {
            var exits = new List<ZoneExit>();
            foreach (var obj in RequireObjects(layer, ExitsLayer))
            {
                var label = Label(obj, ExitsLayer);

                foreach (var flag in new[] { "point", "ellipse" })
                {
                    if (obj.TryGetProperty(flag, out var value) && value.ValueKind == JsonValueKind.True)
                    {
                        throw Error($"{label} é '{flag}', mas a saída precisa ser um retângulo.");
                    }
                }

                foreach (var shape in new[] { "polygon", "polyline", "text", "gid" })
                {
                    if (obj.TryGetProperty(shape, out var value) && value.ValueKind != JsonValueKind.Null)
                    {
                        throw Error($"{label} tem '{shape}', mas a saída precisa ser um retângulo simples.");
                    }
                }

                if (obj.TryGetProperty("rotation", out var rotation)
                    && !(rotation.ValueKind == JsonValueKind.Number && rotation.GetDouble() == 0))
                {
                    throw Error($"{label} tem rotação {Describe(rotation)}, mas a saída não pode ser girada (rotação 0).");
                }

                var x = RequireTileMultiple(obj, "x", label);
                var y = RequireTileMultiple(obj, "y", label);
                var width = RequireTileMultiple(obj, "width", label);
                var height = RequireTileMultiple(obj, "height", label);

                if (width <= 0 || height <= 0)
                {
                    throw Error($"{label} tem {width}×{height} tiles, mas a largura e a altura precisam ser maiores que zero.");
                }

                if (x < 0 || y < 0 || (long)x + width > _width || (long)y + height > _height)
                {
                    throw Error($"{label} ocupa os tiles de ({x}, {y}) a ({x + width - 1}, {y + height - 1}), fora do mapa {_width}×{_height}.");
                }

                var properties = PropertiesOf(obj, label);
                var zone = RequireStringProperty(properties, "destino_zona", label);
                var destinationX = RequireIntProperty(properties, "destino_x", label);
                var destinationY = RequireIntProperty(properties, "destino_y", label);

                exits.Add(new ZoneExit(x, y, width, height, zone, destinationX, destinationY));
            }

            return exits;
        }

        /// <summary>
        /// Lê os pontos da camada <c>pontos</c>. Os pontos <c>tipo = luz</c>
        /// vão para <paramref name="lights"/>, com a posição em pixels como está
        /// no arquivo; os outros voltam na lista.
        /// </summary>
        private List<ZonePoint> ReadPoints(JsonElement layer, List<ZoneLight> lights)
        {
            var points = new List<ZonePoint>();
            foreach (var obj in RequireObjects(layer, PointsLayer))
            {
                var label = Label(obj, PointsLayer);

                if (!obj.TryGetProperty("point", out var isPoint) || isPoint.ValueKind != JsonValueKind.True)
                {
                    throw Error($"{label} não é um ponto; marque-o como ponto no Tiled (\"point\": true).");
                }

                var x = RequireNumber(obj, "x", label);
                var y = RequireNumber(obj, "y", label);
                if (x < 0 || y < 0 || x >= (double)_width * TileSize || y >= (double)_height * TileSize)
                {
                    throw Error($"{label} está em ({Format(x)}, {Format(y)}) px, fora do mapa {_width}×{_height}.");
                }

                var tileX = (int)Math.Floor(x / TileSize);
                var tileY = (int)Math.Floor(y / TileSize);

                var properties = PropertiesOf(obj, label);
                var typeText = RequireStringProperty(properties, "tipo", label);
                if (typeText == LightPointType)
                {
                    // Fonte de luz: sem 'id' obrigatório e fora de Points.
                    var lightRadius = OptionalIntProperty(properties, RadiusProperty, label, 1) ?? ZoneLights.DefaultRadiusTiles;
                    var lightColor = OptionalColorProperty(properties, ColorProperty, label) ?? ZoneLights.DefaultColor;
                    lights.Add(new ZoneLight((float)x, (float)y, lightRadius, lightColor));
                    continue;
                }

                ZonePointType type = typeText switch
                {
                    "entrada" => ZonePointType.Entry,
                    "renascimento" => ZonePointType.Respawn,
                    "monstro" => ZonePointType.Monster,
                    "npc" => ZonePointType.Npc,
                    "local" => ZonePointType.Local,
                    "coleta" => ZonePointType.Gather,
                    _ => throw Error($"{label} tem 'tipo' igual a '{typeText}', mas o esperado é 'entrada', 'renascimento', 'monstro', 'npc', 'local', 'coleta' ou 'luz'."),
                };

                string? id;
                if (type is ZonePointType.Monster or ZonePointType.Npc or ZonePointType.Local or ZonePointType.Gather)
                {
                    id = RequireStringProperty(properties, "id", label);
                }
                else
                {
                    id = OptionalStringProperty(properties, "id", label);
                }

                if (type is ZonePointType.Local or ZonePointType.Gather && !GameDataLoader.IsValidId(id))
                {
                    throw Error(
                        $"{label} tem 'id' igual a '{id}', fora da convenção de id (minúsculas sem acento, algarismos e hífen simples entre as partes).");
                }

                if (type == ZonePointType.Monster)
                {
                    // Só os pontos de monstro leem quantidade, raio e nível; nos outros, são ignorados.
                    var quantity = OptionalIntProperty(properties, QuantityProperty, label, 1) ?? 1;
                    var radius = OptionalIntProperty(properties, RadiusProperty, label, 0) ?? 0;
                    var level = OptionalIntProperty(properties, LevelProperty, label, 1);
                    points.Add(new ZonePoint(tileX, tileY, type, id, quantity, radius, level));
                }
                else if (type == ZonePointType.Local)
                {
                    var radius = OptionalIntProperty(properties, RadiusProperty, label, 0) ?? 0;
                    points.Add(new ZonePoint(tileX, tileY, type, id, Radius: radius));
                }
                else if (type == ZonePointType.Gather)
                {
                    var respawn = OptionalIntProperty(properties, RespawnProperty, label, 1)
                        ?? throw Error(
                            $"{label} não tem a propriedade '{RespawnProperty}' (inteiro maior ou igual a 1, em segundos, tipo 'int' no Tiled).");
                    points.Add(new ZonePoint(tileX, tileY, type, id, RespawnSeconds: respawn));
                }
                else
                {
                    points.Add(new ZonePoint(tileX, tileY, type, id));
                }
            }

            return points;
        }

        private JsonElement.ArrayEnumerator RequireObjects(JsonElement layer, string name)
        {
            var objects = Require(layer, "objects", $"na camada '{name}'");
            if (objects.ValueKind != JsonValueKind.Array)
            {
                throw Error($"o campo 'objects' da camada '{name}' precisa ser uma lista de objetos.");
            }

            foreach (var obj in objects.EnumerateArray())
            {
                if (obj.ValueKind != JsonValueKind.Object)
                {
                    throw Error($"a camada '{name}' tem um item que não é objeto: {Describe(obj)}.");
                }
            }

            return objects.EnumerateArray();
        }

        private static string Label(JsonElement obj, string layer)
        {
            var name = obj.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
            var id = obj.TryGetProperty("id", out var i) && i.ValueKind == JsonValueKind.Number ? i.GetRawText() : "?";
            return string.IsNullOrEmpty(name)
                ? $"o objeto de id {id} da camada '{layer}'"
                : $"o objeto '{name}' (id {id}) da camada '{layer}'";
        }

        private int RequireTileMultiple(JsonElement obj, string field, string label)
        {
            var value = RequireNumber(obj, field, label);
            if (value % TileSize != 0 || Math.Abs(value) > int.MaxValue)
            {
                throw Error($"{label} tem '{field}' igual a {Format(value)} px, mas o esperado é um múltiplo de {TileSize} px.");
            }

            return (int)(value / TileSize);
        }

        private double RequireNumber(JsonElement obj, string field, string label)
        {
            var value = Require(obj, field, label);
            if (value.ValueKind != JsonValueKind.Number)
            {
                throw Error($"{label} tem '{field}' igual a {Describe(value)}, mas o esperado é um número.");
            }

            var number = value.GetDouble();
            if (double.IsNaN(number) || double.IsInfinity(number))
            {
                throw Error($"{label} tem '{field}' fora do intervalo aceito.");
            }

            return number;
        }

        private Dictionary<string, JsonElement> PropertiesOf(JsonElement obj, string label)
        {
            var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            if (!obj.TryGetProperty("properties", out var properties) || properties.ValueKind == JsonValueKind.Null)
            {
                return result;
            }

            if (properties.ValueKind != JsonValueKind.Array)
            {
                throw Error($"{label} tem 'properties' que não é uma lista de propriedades.");
            }

            foreach (var property in properties.EnumerateArray())
            {
                if (property.ValueKind != JsonValueKind.Object
                    || !property.TryGetProperty("name", out var name)
                    || name.ValueKind != JsonValueKind.String)
                {
                    throw Error($"{label} tem uma propriedade sem nome.");
                }

                result[name.GetString()!] = property;
            }

            return result;
        }

        private string RequireStringProperty(Dictionary<string, JsonElement> properties, string name, string label)
        {
            var value = OptionalStringProperty(properties, name, label);
            if (value is null)
            {
                throw Error($"{label} não tem a propriedade '{name}' (texto não vazio, tipo 'string' no Tiled).");
            }

            return value;
        }

        private string? OptionalStringProperty(Dictionary<string, JsonElement> properties, string name, string label)
        {
            if (!properties.TryGetValue(name, out var property))
            {
                return null;
            }

            if (property.TryGetProperty("type", out var type)
                && !(type.ValueKind == JsonValueKind.String && type.GetString() == "string"))
            {
                throw Error($"{label} tem a propriedade '{name}' do tipo {Describe(type)}, mas o esperado é 'string'.");
            }

            if (!property.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.String)
            {
                throw Error($"{label} tem a propriedade '{name}' sem um texto como valor.");
            }

            var text = value.GetString()!;
            return text.Length == 0 ? null : text;
        }

        /// <summary>
        /// Propriedade inteira opcional (tipo <c>int</c> no Tiled) com valor
        /// mínimo; ausente é <c>null</c>.
        /// </summary>
        private int? OptionalIntProperty(
            Dictionary<string, JsonElement> properties, string name, string label, int minValue)
        {
            if (!properties.TryGetValue(name, out var property))
            {
                return null;
            }

            if (!property.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || type.GetString() != "int")
            {
                var actual = property.TryGetProperty("type", out var t) ? Describe(t) : "(sem tipo)";
                throw Error($"{label} tem a propriedade '{name}' do tipo {actual}, mas o esperado é 'int'.");
            }

            if (!property.TryGetProperty("value", out var value)
                || value.ValueKind != JsonValueKind.Number
                || !value.TryGetInt32(out var number)
                || number < minValue)
            {
                var actual = property.TryGetProperty("value", out var v) ? Describe(v) : "(sem valor)";
                throw Error(
                    $"{label} tem a propriedade '{name}' igual a {actual}, mas o esperado é um inteiro maior ou igual a {minValue}.");
            }

            return number;
        }

        private int RequireIntProperty(Dictionary<string, JsonElement> properties, string name, string label)
        {
            if (!properties.TryGetValue(name, out var property))
            {
                throw Error($"{label} não tem a propriedade '{name}' (inteiro maior ou igual a zero, tipo 'int' no Tiled).");
            }

            if (!property.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || type.GetString() != "int")
            {
                var actual = property.TryGetProperty("type", out var t) ? Describe(t) : "(sem tipo)";
                throw Error($"{label} tem a propriedade '{name}' do tipo {actual}, mas o esperado é 'int'.");
            }

            if (!property.TryGetProperty("value", out var value)
                || value.ValueKind != JsonValueKind.Number
                || !value.TryGetInt32(out var number)
                || number < 0)
            {
                var actual = property.TryGetProperty("value", out var v) ? Describe(v) : "(sem valor)";
                throw Error($"{label} tem a propriedade '{name}' igual a {actual}, mas o esperado é um inteiro maior ou igual a zero.");
            }

            return number;
        }

        private JsonElement Require(JsonElement obj, string field, string where)
        {
            if (!obj.TryGetProperty(field, out var value))
            {
                throw Error($"falta o campo '{field}' {where}.");
            }

            return value;
        }

        private string RequireString(JsonElement obj, string field, string where)
        {
            var value = Require(obj, field, where);
            if (value.ValueKind != JsonValueKind.String)
            {
                throw Error($"o campo '{field}' {where} é {Describe(value)}, mas o esperado é um texto.");
            }

            return value.GetString()!;
        }

        private int RequireInt(JsonElement obj, string field, string where)
        {
            var value = Require(obj, field, where);
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number))
            {
                throw Error($"o campo '{field}' {where} é {Describe(value)}, mas o esperado é um número inteiro.");
            }

            return number;
        }

        private static string Describe(JsonElement value)
        {
            var raw = value.GetRawText();
            return raw.Length > 40 ? raw[..40] + "…" : raw;
        }

        private static string Format(double value) => value.ToString(CultureInfo.InvariantCulture);

        private ZoneFormatException Error(string problem) => new(_source, problem);
    }
}
