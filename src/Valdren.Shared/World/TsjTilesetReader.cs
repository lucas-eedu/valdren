using System.Text.Json;

namespace Valdren.Shared.World;

/// <summary>
/// Leitor próprio de tilesets externos salvos pelo Tiled no formato <c>.tsj</c>
/// (JSON). Aceita só tileset de uma imagem em grade com tiles de 32×32 px e
/// recusa o resto com <see cref="ZoneFormatException"/>, cuja mensagem cita o
/// arquivo (ver <c>docs/tecnico/formato-de-zona.md</c>). Da lista opcional
/// <c>tiles</c>, lê a propriedade <c>colide</c> e a animação de cada tile.
/// </summary>
public static class TsjTilesetReader
{
    /// <summary>
    /// Propriedade dos tiles (lista <c>tiles</c>) que faz o tile bloquear a
    /// passagem em qualquer camada de desenho (tipo <c>bool</c> no Tiled;
    /// ausente é <c>false</c>).
    /// </summary>
    public const string CollidesProperty = "colide";

    /// <summary>Lê o arquivo <c>.tsj</c> do caminho informado.</summary>
    /// <param name="path">Caminho do arquivo; também vai nas mensagens de erro.</param>
    /// <returns>O tileset lido.</returns>
    /// <exception cref="ZoneFormatException">O conteúdo está fora do formato aceito.</exception>
    public static ZoneTileset ReadFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var json = File.ReadAllText(path);
        return Read(json, path);
    }

    /// <summary>Lê o texto JSON de um tileset <c>.tsj</c>.</summary>
    /// <param name="json">Conteúdo do arquivo.</param>
    /// <param name="sourceName">Nome do arquivo, citado nas mensagens de erro.</param>
    /// <returns>O tileset lido.</returns>
    /// <exception cref="ZoneFormatException">O conteúdo está fora do formato aceito.</exception>
    public static ZoneTileset Read(string json, string sourceName)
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
            return ReadTileset(document.RootElement, sourceName);
        }
    }

    private static ZoneTileset ReadTileset(JsonElement root, string source)
    {
        ZoneFormatException Error(string problem) => new(source, problem);

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw Error("o conteúdo precisa ser um objeto JSON de tileset do Tiled.");
        }

        if (root.TryGetProperty("type", out var type)
            && !(type.ValueKind == JsonValueKind.String && type.GetString() == "tileset"))
        {
            throw Error($"o campo 'type' é {Describe(type)}, mas o esperado é 'tileset'.");
        }

        var tileWidth = RequireInt(root, "tilewidth", source);
        var tileHeight = RequireInt(root, "tileheight", source);
        foreach (var (field, value) in new[] { ("tilewidth", tileWidth), ("tileheight", tileHeight) })
        {
            if (value != TmjZoneReader.TileSize)
            {
                throw Error($"o campo '{field}' é {value}, mas o esperado é {TmjZoneReader.TileSize}.");
            }
        }

        if (!root.TryGetProperty("image", out var imageElement)
            || imageElement.ValueKind != JsonValueKind.String
            || imageElement.GetString()!.Length == 0)
        {
            throw Error("falta o campo 'image' (texto não vazio); só é aceito tileset de uma imagem em grade, não coleção de imagens.");
        }

        var image = imageElement.GetString()!;
        var columns = RequirePositive(root, "columns", source);
        var tileCount = RequirePositive(root, "tilecount", source);
        var imageWidth = RequirePositive(root, "imagewidth", source);
        var imageHeight = RequirePositive(root, "imageheight", source);
        var margin = OptionalNonNegative(root, "margin", source);
        var spacing = OptionalNonNegative(root, "spacing", source);

        var rows = (tileCount + columns - 1) / columns;
        var neededWidth = (2L * margin) + ((long)columns * tileWidth) + ((long)(columns - 1) * spacing);
        var neededHeight = (2L * margin) + ((long)rows * tileHeight) + ((long)(rows - 1) * spacing);
        if (neededWidth > imageWidth || neededHeight > imageHeight)
        {
            throw Error(
                $"{tileCount} tiles em {columns} colunas precisam de uma imagem de pelo menos {neededWidth}×{neededHeight} px, mas 'imagewidth'×'imageheight' é {imageWidth}×{imageHeight}.");
        }

        var (colliding, animations) = ReadTiles(root, tileCount, source);

        return new ZoneTileset(image, imageWidth, imageHeight, columns, tileCount, tileWidth, tileHeight, margin, spacing)
        {
            CollidingTiles = colliding,
            Animations = animations,
        };
    }

    /// <summary>
    /// Lê a lista opcional <c>tiles</c>: a propriedade <c>colide</c> (tipo
    /// <c>bool</c>) e a animação de cada tile. As outras propriedades e campos
    /// dos tiles são ignorados.
    /// </summary>
    private static (HashSet<int> Colliding, Dictionary<int, IReadOnlyList<ZoneTileFrame>> Animations) ReadTiles(
        JsonElement root, int tileCount, string source)
    {
        ZoneFormatException Error(string problem) => new(source, problem);

        var colliding = new HashSet<int>();
        var animations = new Dictionary<int, IReadOnlyList<ZoneTileFrame>>();
        if (!root.TryGetProperty("tiles", out var tiles) || tiles.ValueKind == JsonValueKind.Null)
        {
            return (colliding, animations);
        }

        if (tiles.ValueKind != JsonValueKind.Array)
        {
            throw Error($"o campo 'tiles' é {Describe(tiles)}, mas o esperado é uma lista.");
        }

        var seen = new HashSet<int>();
        var index = 0;
        foreach (var tile in tiles.EnumerateArray())
        {
            if (tile.ValueKind != JsonValueKind.Object)
            {
                throw Error($"o item {index} da lista 'tiles' é {Describe(tile)}, mas o esperado é um objeto.");
            }

            if (!tile.TryGetProperty("id", out var idElement)
                || idElement.ValueKind != JsonValueKind.Number
                || !idElement.TryGetInt32(out var id)
                || id < 0
                || id >= tileCount)
            {
                var actual = tile.TryGetProperty("id", out var i) ? Describe(i) : "(ausente)";
                throw Error(
                    $"o item {index} da lista 'tiles' tem 'id' igual a {actual}, mas o esperado é um inteiro de 0 a {tileCount - 1}.");
            }

            if (!seen.Add(id))
            {
                throw Error($"o tile de id {id} aparece mais de uma vez na lista 'tiles'.");
            }

            var label = $"o tile de id {id}";
            if (ReadCollides(tile, label, source))
            {
                colliding.Add(id);
            }

            if (ReadAnimation(tile, id, tileCount, source) is { } frames)
            {
                animations[id] = frames;
            }

            index++;
        }

        return (colliding, animations);
    }

    /// <summary>Propriedade <c>colide</c> do tile (tipo <c>bool</c>); ausente é <c>false</c>.</summary>
    private static bool ReadCollides(JsonElement tile, string label, string source)
    {
        ZoneFormatException Error(string problem) => new(source, problem);

        if (!tile.TryGetProperty("properties", out var properties) || properties.ValueKind == JsonValueKind.Null)
        {
            return false;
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

            if (name.GetString() != CollidesProperty)
            {
                continue;
            }

            if (!property.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String
                || type.GetString() != "bool")
            {
                var actual = property.TryGetProperty("type", out var t) ? Describe(t) : "(sem tipo)";
                throw Error($"{label} tem a propriedade '{CollidesProperty}' do tipo {actual}, mas o esperado é 'bool'.");
            }

            if (!property.TryGetProperty("value", out var value)
                || value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                var actual = property.TryGetProperty("value", out var v) ? Describe(v) : "(sem valor)";
                throw Error($"{label} tem a propriedade '{CollidesProperty}' igual a {actual}, mas o esperado é true ou false.");
            }

            return value.ValueKind == JsonValueKind.True;
        }

        return false;
    }

    /// <summary>Lista opcional <c>animation</c> do tile; ausente ou <c>null</c> é <c>null</c>.</summary>
    private static List<ZoneTileFrame>? ReadAnimation(JsonElement tile, int id, int tileCount, string source)
    {
        ZoneFormatException Error(string problem) => new(source, problem);
        var label = $"o tile de id {id}";

        if (!tile.TryGetProperty("animation", out var animation) || animation.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (animation.ValueKind != JsonValueKind.Array || animation.GetArrayLength() == 0)
        {
            throw Error($"{label} tem 'animation' igual a {Describe(animation)}, mas o esperado é uma lista não vazia de quadros.");
        }

        var frames = new List<ZoneTileFrame>();
        var index = 0;
        foreach (var frame in animation.EnumerateArray())
        {
            var frameLabel = $"o quadro {index} da animação do tile de id {id}";
            if (frame.ValueKind != JsonValueKind.Object)
            {
                throw Error($"{frameLabel} é {Describe(frame)}, mas o esperado é um objeto com 'tileid' e 'duration'.");
            }

            if (!frame.TryGetProperty("tileid", out var tileIdElement)
                || tileIdElement.ValueKind != JsonValueKind.Number
                || !tileIdElement.TryGetInt32(out var tileId)
                || tileId < 0
                || tileId >= tileCount)
            {
                var actual = frame.TryGetProperty("tileid", out var t) ? Describe(t) : "(ausente)";
                throw Error($"{frameLabel} tem 'tileid' igual a {actual}, mas o esperado é um inteiro de 0 a {tileCount - 1}.");
            }

            if (!frame.TryGetProperty("duration", out var durationElement)
                || durationElement.ValueKind != JsonValueKind.Number
                || !durationElement.TryGetInt32(out var duration)
                || duration <= 0)
            {
                var actual = frame.TryGetProperty("duration", out var d) ? Describe(d) : "(ausente)";
                throw Error(
                    $"{frameLabel} tem 'duration' igual a {actual}, mas o esperado é um inteiro maior que zero (milissegundos).");
            }

            frames.Add(new ZoneTileFrame(tileId, duration));
            index++;
        }

        return frames;
    }

    private static int RequireInt(JsonElement root, string field, string source)
    {
        if (!root.TryGetProperty(field, out var value))
        {
            throw new ZoneFormatException(source, $"falta o campo '{field}' no tileset.");
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number))
        {
            throw new ZoneFormatException(source, $"o campo '{field}' é {Describe(value)}, mas o esperado é um número inteiro.");
        }

        return number;
    }

    private static int RequirePositive(JsonElement root, string field, string source)
    {
        var number = RequireInt(root, field, source);
        if (number <= 0)
        {
            throw new ZoneFormatException(source, $"o campo '{field}' é {number}, mas o esperado é um inteiro maior que zero.");
        }

        return number;
    }

    private static int OptionalNonNegative(JsonElement root, string field, string source)
    {
        if (!root.TryGetProperty(field, out _))
        {
            return 0;
        }

        var number = RequireInt(root, field, source);
        if (number < 0)
        {
            throw new ZoneFormatException(source, $"o campo '{field}' é {number}, mas o esperado é um inteiro maior ou igual a zero.");
        }

        return number;
    }

    private static string Describe(JsonElement value)
    {
        var raw = value.GetRawText();
        return raw.Length > 40 ? raw[..40] + "…" : raw;
    }
}
