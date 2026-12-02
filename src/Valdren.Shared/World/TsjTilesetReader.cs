using System.Text.Json;

namespace Valdren.Shared.World;

/// <summary>
/// Leitor próprio de tilesets externos salvos pelo Tiled no formato <c>.tsj</c>
/// (JSON). Aceita só tileset de uma imagem em grade com tiles de 32×32 px e
/// recusa o resto com <see cref="ZoneFormatException"/>, cuja mensagem cita o
/// arquivo (ver <c>docs/tecnico/formato-de-zona.md</c>).
/// </summary>
public static class TsjTilesetReader
{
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

        return new ZoneTileset(image, imageWidth, imageHeight, columns, tileCount, tileWidth, tileHeight, margin, spacing);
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
