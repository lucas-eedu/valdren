using System.Net;
using Valdren.Launcher.Core;

namespace Valdren.Tests.Launcher;

public sealed class NewsCacheTests : IDisposable
{
    private const string Url = "https://exemplo.com/noticias.json";

    private const string OnlineJson = """
        {"noticias": [{"titulo": "Da rede", "data": "2026-12-25", "texto": "baixada"}]}
        """;

    private const string SavedJson = """
        {"noticias": [{"titulo": "Salva", "data": "2026-12-05", "texto": "cópia"}]}
        """;

    private const string DefaultJson = """
        {"noticias": [{"titulo": "Padrão", "data": "2026-12-01", "texto": "embutida"}]}
        """;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly TempDirectory _data = new();

    public void Dispose() => _data.Dispose();

    private string CachePath => Path.Combine(_data.Path, NewsCache.CacheFileName);

    private NewsCache Cache(FakeHandler handler, string? url = Url) =>
        new(url, Timeout, handler, _data.Path, DefaultJson);

    [Fact]
    public async Task Success_SavesCopyAndReturnsOnline()
    {
        var handler = FakeHandler.Responding(HttpStatusCode.OK, OnlineJson);

        var result = await Cache(handler).LoadAsync();

        Assert.Equal(NewsSource.Online, result.Source);
        Assert.Equal("online", result.SourceText);
        Assert.Equal("Da rede", Assert.Single(result.Items).Title);
        Assert.Equal(OnlineJson, File.ReadAllText(CachePath));
        Assert.Equal(1, handler.Calls);
        Assert.Equal(new Uri(Url), handler.LastUri);
    }

    [Fact]
    public async Task NetworkFailure_ReturnsSavedCopy()
    {
        File.WriteAllText(CachePath, SavedJson);
        var handler = FakeHandler.Throwing();

        var result = await Cache(handler).LoadAsync();

        Assert.Equal(NewsSource.SavedCopy, result.Source);
        Assert.Equal("cópia salva", result.SourceText);
        Assert.Equal("Salva", Assert.Single(result.Items).Title);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task HttpError_ReturnsSavedCopy()
    {
        File.WriteAllText(CachePath, SavedJson);
        var handler = FakeHandler.Responding(HttpStatusCode.NotFound, OnlineJson);

        var result = await Cache(handler).LoadAsync();

        Assert.Equal(NewsSource.SavedCopy, result.Source);
        Assert.Equal(SavedJson, File.ReadAllText(CachePath));
    }

    [Fact]
    public async Task FailureWithoutCopy_ReturnsDefault()
    {
        var handler = FakeHandler.Throwing();

        var result = await Cache(handler).LoadAsync();

        Assert.Equal(NewsSource.Default, result.Source);
        Assert.Equal("padrão", result.SourceText);
        Assert.Equal("Padrão", Assert.Single(result.Items).Title);
        Assert.False(File.Exists(CachePath));
    }

    [Fact]
    public async Task InvalidJsonFromNetwork_KeepsGoodCopy()
    {
        File.WriteAllText(CachePath, SavedJson);
        var handler = FakeHandler.Responding(HttpStatusCode.OK, "{ isto não é json");

        var result = await Cache(handler).LoadAsync();

        Assert.Equal(NewsSource.SavedCopy, result.Source);
        Assert.Equal("Salva", Assert.Single(result.Items).Title);
        Assert.Equal(SavedJson, File.ReadAllText(CachePath));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("http://exemplo.com/noticias.json")]
    [InlineData("não é url")]
    [InlineData("file:///c:/noticias.json")]
    public async Task EmptyOrNonHttpsUrl_DoesNotCallHandler(string? url)
    {
        var handler = FakeHandler.Responding(HttpStatusCode.OK, OnlineJson);

        var result = await Cache(handler, url).LoadAsync();

        Assert.Equal(0, handler.Calls);
        Assert.Equal(NewsSource.Default, result.Source);
    }

    [Fact]
    public async Task EmptyUrl_UsesSavedCopy()
    {
        File.WriteAllText(CachePath, SavedJson);
        var handler = FakeHandler.Responding(HttpStatusCode.OK, OnlineJson);

        var result = await Cache(handler, string.Empty).LoadAsync();

        Assert.Equal(0, handler.Calls);
        Assert.Equal(NewsSource.SavedCopy, result.Source);
    }

    [Fact]
    public async Task InvalidSavedCopy_FallsBackToDefault()
    {
        File.WriteAllText(CachePath, "lixo");
        var handler = FakeHandler.Throwing();

        var result = await Cache(handler).LoadAsync();

        Assert.Equal(NewsSource.Default, result.Source);
    }

    [Fact]
    public async Task WithoutDefaultOverride_UsesEmbeddedFile()
    {
        var handler = FakeHandler.Throwing();
        var cache = new NewsCache(string.Empty, Timeout, handler, _data.Path);

        var result = await cache.LoadAsync();

        Assert.Equal(NewsSource.Default, result.Source);
        Assert.Equal(2, result.Items.Count);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> _respond;

        private FakeHandler(Func<HttpResponseMessage> respond) => _respond = respond;

        public int Calls { get; private set; }

        public Uri? LastUri { get; private set; }

        public static FakeHandler Responding(HttpStatusCode status, string body) =>
            new(() => new HttpResponseMessage(status) { Content = new StringContent(body) });

        public static FakeHandler Throwing() =>
            new(() => throw new HttpRequestException("sem rede"));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastUri = request.RequestUri;
            return Task.FromResult(_respond());
        }
    }
}
