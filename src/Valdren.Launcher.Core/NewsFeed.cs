using System.Globalization;
using System.Text.Json;

namespace Valdren.Launcher.Core;

/// <summary>Tipo de um item do quadro de notícias.</summary>
public enum NewsKind
{
    /// <summary>Notícia comum (<c>"noticia"</c>).</summary>
    News,

    /// <summary>Anúncio, mostrado com destaque (<c>"anuncio"</c>).</summary>
    Announcement,
}

/// <summary>Um item do quadro de notícias do launcher.</summary>
/// <param name="Title">Título (<c>titulo</c>), nunca vazio.</param>
/// <param name="Date">Data (<c>data</c>, no formato <c>AAAA-MM-DD</c>).</param>
/// <param name="Text">Texto (<c>texto</c>); vazio se faltar.</param>
/// <param name="Link">Link opcional (<c>link</c>); nulo se faltar ou estiver vazio.</param>
/// <param name="Kind">Tipo (<c>tipo</c>); desconhecido ou ausente vira notícia.</param>
public sealed record NewsItem(string Title, DateOnly Date, string Text, string? Link, NewsKind Kind);

/// <summary>
/// Leitura do JSON de notícias do launcher: um objeto com a lista
/// <c>noticias</c>, cada item com <c>titulo</c>, <c>data</c>
/// (<c>AAAA-MM-DD</c>), <c>texto</c>, <c>link</c> opcional e <c>tipo</c>
/// (<c>"noticia"</c> ou <c>"anuncio"</c>).
/// </summary>
public static class NewsFeed
{
    /// <summary>Quantidade máxima de itens devolvidos.</summary>
    public const int MaxItems = 20;

    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>
    /// Lê o JSON de notícias. Item sem título ou com data inválida é
    /// descartado e o resto da lista vale. O resultado vem da data mais nova
    /// para a mais antiga, com no máximo <see cref="MaxItems"/> itens.
    /// </summary>
    /// <returns>
    /// <c>false</c> se o texto não é JSON válido ou não tem a lista
    /// <c>noticias</c>; nesse caso <paramref name="items"/> fica vazia.
    /// </returns>
    public static bool TryParse(string? json, out IReadOnlyList<NewsItem> items)
    {
        items = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return false;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("noticias", out var list)
                || list.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var parsed = new List<NewsItem>();
            foreach (var element in list.EnumerateArray())
            {
                if (TryReadItem(element, out var item))
                {
                    parsed.Add(item);
                }
            }

            items = parsed
                .OrderByDescending(item => item.Date)
                .Take(MaxItems)
                .ToList();
            return true;
        }
    }

    private static bool TryReadItem(JsonElement element, out NewsItem item)
    {
        item = null!;
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var title = ReadString(element, "titulo")?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            return false;
        }

        var dateText = ReadString(element, "data");
        if (dateText is null
            || !DateOnly.TryParseExact(dateText, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return false;
        }

        var text = ReadString(element, "texto")?.Trim() ?? string.Empty;
        var link = ReadString(element, "link")?.Trim();
        var kind = ReadString(element, "tipo") == "anuncio" ? NewsKind.Announcement : NewsKind.News;

        item = new NewsItem(title, date, text, string.IsNullOrEmpty(link) ? null : link, kind);
        return true;
    }

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
