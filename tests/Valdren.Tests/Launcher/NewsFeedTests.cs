using System.Text;
using Valdren.Launcher.Core;

namespace Valdren.Tests.Launcher;

public class NewsFeedTests
{
    private static string DefaultFile() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "launcher", "noticias-padrao.json"));

    [Fact]
    public void DefaultFile_IsReadNewestFirst()
    {
        Assert.True(NewsFeed.TryParse(DefaultFile(), out var items));

        Assert.Equal(2, items.Count);
        Assert.Equal("Abertura do teste fechado", items[0].Title);
        Assert.Equal(NewsKind.Announcement, items[0].Kind);
        Assert.Equal("A Vila de Tharn acende as tochas", items[1].Title);
        Assert.Equal(NewsKind.News, items[1].Kind);
        Assert.True(items[0].Date > items[1].Date);
        Assert.All(items, item => Assert.False(string.IsNullOrWhiteSpace(item.Text)));
    }

    [Fact]
    public void DefaultFile_IsMarkedProvisional()
    {
        Assert.Contains("\"provisorio\": true", DefaultFile(), StringComparison.Ordinal);
    }

    [Fact]
    public void EmbeddedDefault_MatchesDataFile()
    {
        Assert.True(NewsFeed.TryParse(NewsCache.ReadEmbeddedDefault(), out var embedded));
        Assert.True(NewsFeed.TryParse(DefaultFile(), out var file));

        Assert.Equal(file, embedded);
    }

    [Fact]
    public void Parse_OrdersByDateDescending()
    {
        const string json = """
            {"noticias": [
              {"titulo": "B", "data": "2026-12-01", "texto": "b"},
              {"titulo": "C", "data": "2026-12-15", "texto": "c"},
              {"titulo": "A", "data": "2025-01-31", "texto": "a"}
            ]}
            """;

        Assert.True(NewsFeed.TryParse(json, out var items));

        Assert.Equal(["C", "B", "A"], items.Select(item => item.Title));
    }

    [Fact]
    public void Parse_DropsItemsWithoutTitleOrWithInvalidDate()
    {
        const string json = """
            {"noticias": [
              {"titulo": "Boa", "data": "2026-12-01", "texto": "ok", "link": "https://exemplo.com", "tipo": "anuncio"},
              {"titulo": "", "data": "2026-12-02", "texto": "sem título"},
              {"titulo": "   ", "data": "2026-12-02", "texto": "título em branco"},
              {"data": "2026-12-03", "texto": "sem campo de título"},
              {"titulo": "Data ruim", "data": "01/12/2026", "texto": "x"},
              {"titulo": "Data impossível", "data": "2026-02-30", "texto": "x"},
              {"titulo": "Sem data", "texto": "x"},
              {"titulo": 42, "data": "2026-12-04"},
              "não é objeto",
              {"titulo": "Sem texto", "data": "2026-11-30"}
            ]}
            """;

        Assert.True(NewsFeed.TryParse(json, out var items));

        Assert.Equal(["Boa", "Sem texto"], items.Select(item => item.Title));
        Assert.Equal("https://exemplo.com", items[0].Link);
        Assert.Equal(NewsKind.Announcement, items[0].Kind);
        Assert.Equal(new DateOnly(2026, 12, 1), items[0].Date);
        Assert.Equal(string.Empty, items[1].Text);
        Assert.Null(items[1].Link);
        Assert.Equal(NewsKind.News, items[1].Kind);
    }

    [Fact]
    public void Parse_LimitsToTwentyNewest()
    {
        var builder = new StringBuilder("{\"noticias\": [");
        for (var day = 1; day <= 25; day++)
        {
            if (day > 1)
            {
                builder.Append(',');
            }

            builder.Append($"{{\"titulo\": \"N{day}\", \"data\": \"2026-12-{day:00}\", \"texto\": \"t\"}}");
        }

        builder.Append("]}");

        Assert.True(NewsFeed.TryParse(builder.ToString(), out var items));

        Assert.Equal(NewsFeed.MaxItems, items.Count);
        Assert.Equal("N25", items[0].Title);
        Assert.Equal("N6", items[^1].Title);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("[]")]
    [InlineData("{\"outra\": []}")]
    [InlineData("{\"noticias\": {}}")]
    [InlineData("{\"noticias\": [")]
    public void Parse_RejectsInvalidDocuments(string? json)
    {
        Assert.False(NewsFeed.TryParse(json, out var items));
        Assert.Empty(items);
    }
}
