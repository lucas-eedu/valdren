using System.Globalization;
using System.Text;
using System.Text.Json;
using Valdren.Shared.World;

namespace Valdren.ZoneGen;

/// <summary>
/// Escrita determinística do <c>.tmj</c> gerado (chaves em ordem fixa,
/// quebra de linha LF, camadas em CSV com uma linha do mapa por linha do
/// arquivo) e leitura da marca <c>ajustada_a_mao</c> de um mapa existente.
/// </summary>
public static class TmjWriter
{
    /// <summary>Propriedade do mapa que marca a zona como ajustada à mão.</summary>
    public const string AdjustedProperty = "ajustada_a_mao";

    /// <summary>Caminho do tileset de terreno, relativo a <c>data/zones/</c>.</summary>
    public const string TilesetSource = "../tilesets/lpc-terreno.tsj";

    private const int Tile = 32;

    /// <summary>Monta o texto do <c>.tmj</c>.</summary>
    public static string Write(GeneratedZone zone)
    {
        var config = zone.Config;
        var exits = new List<object>();
        var nextId = 1;
        foreach (var exit in config.Exits)
        {
            exits.Add(Exit(nextId++, exit));
        }

        var points = new List<object>();
        foreach (var point in config.Points)
        {
            points.Add(Point(nextId++, point));
        }

        // Propriedades do mapa em ordem alfabética; 'bonus_grupo_*', 'luz_ambiente'
        // e 'segura' só quando a configuração pede, para as zonas sem elas
        // saírem iguais a antes.
        var mapProperties = new List<object>();
        if (config.PartyBonus is { } bonus)
        {
            mapProperties.Add(Property(TmjZoneReader.PartyBonusLootProperty, "int", bonus.LootPercent));
            mapProperties.Add(Property(TmjZoneReader.PartyBonusExperienceProperty, "int", bonus.ExperiencePercent));
        }

        mapProperties.Add(Property("gerador", "string", "v2"));
        if (config.AmbientLight is not null)
        {
            mapProperties.Add(Property("luz_ambiente", "color", config.AmbientLight));
        }

        mapProperties.Add(Property("provisorio", "bool", true));
        if (config.Safe)
        {
            mapProperties.Add(Property("segura", "bool", true));
        }

        mapProperties.Add(Property("semente", "int", config.Seed));

        var map = new Obj
        {
            ["compressionlevel"] = -1,
            ["height"] = zone.Height,
            ["infinite"] = false,
            ["layers"] = new List<object>
            {
                TileLayer(1, "chao", zone.Ground, zone, visible: true, opacity: "1"),
                TileLayer(2, "chao_2", zone.Ground2, zone, visible: true, opacity: "1"),
                TileLayer(3, "decoracao", zone.Decoration, zone, visible: true, opacity: "1"),
                TileLayer(4, "objetos", zone.Objects, zone, visible: true, opacity: "1"),
                TileLayer(5, "acima", zone.Above, zone, visible: true, opacity: "1"),
                TileLayer(6, "colisao", zone.Collision, zone, visible: false, opacity: "0.5"),
                ObjectLayer(7, "saidas", exits),
                ObjectLayer(8, "pontos", points),
            },
            ["nextlayerid"] = 9,
            ["nextobjectid"] = nextId,
            ["orientation"] = "orthogonal",
            ["properties"] = mapProperties,
            ["renderorder"] = "right-down",
            ["tiledversion"] = "1.10.2",
            ["tileheight"] = Tile,
            ["tilesets"] = Tilesets(zone),
            ["tilewidth"] = Tile,
            ["type"] = "map",
            ["version"] = "1.10",
            ["width"] = zone.Width,
        };

        return Json.Write(map);
    }

    /// <summary>
    /// Diz se o mapa tem a propriedade <c>ajustada_a_mao</c> igual a
    /// <c>true</c>.
    /// </summary>
    /// <exception cref="JsonException">O texto não é JSON válido.</exception>
    public static bool IsAdjustedByHand(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("properties", out var properties)
            || properties.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var property in properties.EnumerateArray())
        {
            if (property.ValueKind == JsonValueKind.Object
                && property.TryGetProperty("name", out var name)
                && name.ValueKind == JsonValueKind.String
                && name.GetString() == AdjustedProperty
                && property.TryGetProperty("value", out var value)
                && value.ValueKind == JsonValueKind.True)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Os tilesets do mapa, com os <c>firstgid</c> da lista do gerador, na
    /// ordem dela (crescente): os marcados com <c>sempre</c> sempre, e cada um
    /// dos outros só se algum tile dele aparece numa camada de tiles.
    /// </summary>
    private static List<object> Tilesets(GeneratedZone zone)
    {
        var items = zone.TilesetList.Items;
        var used = new bool[items.Count];
        foreach (var layer in new[] { zone.Ground, zone.Ground2, zone.Decoration, zone.Objects, zone.Above, zone.Collision })
        {
            foreach (var gid in layer)
            {
                if (gid != 0)
                {
                    used[zone.TilesetList.Split(gid).Index] = true;
                }
            }
        }

        var list = new List<object>();
        for (var i = 0; i < items.Count; i++)
        {
            if (!items[i].Always && !used[i])
            {
                continue;
            }

            list.Add(new Obj { ["firstgid"] = items[i].FirstGid, ["source"] = "../tilesets/" + items[i].File });
        }

        return list;
    }

    private static Obj Property(string name, string type, object value) => new()
    {
        ["name"] = name,
        ["type"] = type,
        ["value"] = value,
    };

    private static Obj Exit(int id, ExitConfig exit)
    {
        var properties = new List<object>
        {
            Property("destino_x", "int", exit.DestinationX),
            Property("destino_y", "int", exit.DestinationY),
            Property("destino_zona", "string", exit.DestinationZone),
        };
        if (exit.Reserved)
        {
            properties.Add(Property("reservada", "bool", true));
        }

        return new Obj
        {
            ["height"] = exit.Height * Tile,
            ["id"] = id,
            ["name"] = exit.Name,
            ["properties"] = properties,
            ["rotation"] = 0,
            ["type"] = "",
            ["visible"] = true,
            ["width"] = exit.Width * Tile,
            ["x"] = exit.X * Tile,
            ["y"] = exit.Y * Tile,
        };
    }

    /// <summary>Ponto no centro do tile, com as propriedades em ordem alfabética.</summary>
    private static Obj Point(int id, PointConfig point)
    {
        var properties = new List<object>();
        if (point.Id is not null)
        {
            properties.Add(Property("id", "string", point.Id));
        }

        if (point.Level is { } level)
        {
            properties.Add(Property("nivel", "int", level));
        }

        if (point.Quantity is { } quantity)
        {
            properties.Add(Property("quantidade", "int", quantity));
        }

        if (point.Radius is { } radius)
        {
            properties.Add(Property("raio", "int", radius));
        }

        if (point.Respawn is { } respawn)
        {
            properties.Add(Property("reaparecimento", "int", respawn));
        }

        properties.Add(Property("tipo", "string", point.Type));

        return new Obj
        {
            ["height"] = 0,
            ["id"] = id,
            ["name"] = point.Name,
            ["point"] = true,
            ["properties"] = properties,
            ["rotation"] = 0,
            ["type"] = "",
            ["visible"] = true,
            ["width"] = 0,
            ["x"] = (point.X * Tile) + (Tile / 2),
            ["y"] = (point.Y * Tile) + (Tile / 2),
        };
    }

    private static Obj TileLayer(int id, string name, uint[] tiles, GeneratedZone zone, bool visible, string opacity) => new()
    {
        ["data"] = new Rows(tiles, zone.Width, zone.Height),
        ["height"] = zone.Height,
        ["id"] = id,
        ["name"] = name,
        ["opacity"] = new RawNumber(opacity),
        ["type"] = "tilelayer",
        ["visible"] = visible,
        ["width"] = zone.Width,
        ["x"] = 0,
        ["y"] = 0,
    };

    private static Obj ObjectLayer(int id, string name, List<object> objects) => new()
    {
        ["draworder"] = "topdown",
        ["id"] = id,
        ["name"] = name,
        ["objects"] = objects,
        ["opacity"] = 1,
        ["type"] = "objectgroup",
        ["visible"] = true,
        ["x"] = 0,
        ["y"] = 0,
    };

    /// <summary>Objeto JSON com as chaves na ordem de inserção.</summary>
    private sealed class Obj : List<KeyValuePair<string, object>>
    {
        public object this[string key]
        {
            set => Add(new KeyValuePair<string, object>(key, value));
        }
    }

    /// <summary>Grade de tiles escrita com uma linha do mapa por linha do arquivo.</summary>
    private sealed record Rows(uint[] Tiles, int Width, int Height);

    /// <summary>Número já formatado (por exemplo, 0.5).</summary>
    private sealed record RawNumber(string Text);

    /// <summary>Escritor de JSON indentado, determinístico, com quebra de linha LF.</summary>
    private static class Json
    {
        public static string Write(object value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object value, int depth)
        {
            switch (value)
            {
                case Obj obj:
                    WriteObject(sb, obj, depth);
                    break;
                case Rows rows:
                    WriteRows(sb, rows, depth);
                    break;
                case List<object> list:
                    WriteList(sb, list, depth);
                    break;
                case string text:
                    WriteString(sb, text);
                    break;
                case bool flag:
                    sb.Append(flag ? "true" : "false");
                    break;
                case int number:
                    sb.Append(number.ToString(CultureInfo.InvariantCulture));
                    break;
                case RawNumber raw:
                    sb.Append(raw.Text);
                    break;
                default:
                    throw new InvalidOperationException($"Tipo sem escrita em JSON: {value.GetType()}");
            }
        }

        private static void WriteObject(StringBuilder sb, Obj obj, int depth)
        {
            if (obj.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            sb.Append("{\n");
            for (var i = 0; i < obj.Count; i++)
            {
                Indent(sb, depth + 1);
                WriteString(sb, obj[i].Key);
                sb.Append(": ");
                WriteValue(sb, obj[i].Value, depth + 1);
                sb.Append(i < obj.Count - 1 ? ",\n" : "\n");
            }

            Indent(sb, depth);
            sb.Append('}');
        }

        private static void WriteList(StringBuilder sb, List<object> list, int depth)
        {
            if (list.Count == 0)
            {
                sb.Append("[]");
                return;
            }

            sb.Append("[\n");
            for (var i = 0; i < list.Count; i++)
            {
                Indent(sb, depth + 1);
                WriteValue(sb, list[i], depth + 1);
                sb.Append(i < list.Count - 1 ? ",\n" : "\n");
            }

            Indent(sb, depth);
            sb.Append(']');
        }

        private static void WriteRows(StringBuilder sb, Rows rows, int depth)
        {
            sb.Append("[\n");
            for (var y = 0; y < rows.Height; y++)
            {
                Indent(sb, depth + 1);
                for (var x = 0; x < rows.Width; x++)
                {
                    sb.Append(rows.Tiles[(y * rows.Width) + x].ToString(CultureInfo.InvariantCulture));
                    if (x < rows.Width - 1)
                    {
                        sb.Append(", ");
                    }
                }

                sb.Append(y < rows.Height - 1 ? ",\n" : "\n");
            }

            Indent(sb, depth);
            sb.Append(']');
        }

        private static void WriteString(StringBuilder sb, string text)
        {
            sb.Append('"');
            foreach (var c in text)
            {
                switch (c)
                {
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }

            sb.Append('"');
        }

        private static void Indent(StringBuilder sb, int depth) => sb.Append(' ', depth * 2);
    }
}
