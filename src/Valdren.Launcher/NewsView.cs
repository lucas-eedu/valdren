using System.Globalization;
using Valdren.Launcher.Core;

namespace Valdren.Launcher;

/// <summary>Um item de notícia pronto para o quadro da janela.</summary>
/// <param name="Title">Título.</param>
/// <param name="DateText">Data no formato <c>dd/MM/aaaa</c>.</param>
/// <param name="Text">Texto.</param>
/// <param name="Link">Link <c>https://</c>; vazio se não houver.</param>
/// <param name="IsAnnouncement">É anúncio (mostrado com destaque).</param>
public sealed record NewsView(string Title, string DateText, string Text, string Link, bool IsAnnouncement)
{
    /// <summary>Há link para abrir.</summary>
    public bool HasLink => Link.Length > 0;

    /// <summary>Converte um item lido do JSON; link que não seja <c>https://</c> é descartado.</summary>
    public static NewsView From(NewsItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var link = LauncherConfig.IsHttpsUrl(item.Link) ? item.Link! : string.Empty;
        return new NewsView(
            item.Title,
            item.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            item.Text,
            link,
            item.Kind == NewsKind.Announcement);
    }
}
