using System.Text.Json.Nodes;
using Valdren.Shared.Audio;

namespace Valdren.Tests;

/// <summary>
/// Leitura e validação de <c>data/sons.json</c> (#273) pelo
/// <see cref="SoundDataParser"/>: o arquivo real e variações inválidas.
/// </summary>
public class SoundDataTests
{
    private static string RealText => File.ReadAllText(Path.Combine(TestGameData.DataDir, "sons.json"));

    private static SoundData Real
    {
        get
        {
            var result = SoundDataParser.Parse(RealText);
            Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
            return result.Data!;
        }
    }

    [Fact]
    public void RealFile_LoadsWithoutErrors_AndHasEveryEvent()
    {
        var result = SoundDataParser.Parse(RealText);

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.Empty(result.Errors);
        Assert.Equal(22, SoundEvents.All.Count);
        Assert.Equal(SoundEvents.All.Count, SoundEvents.All.Distinct().Count());
        foreach (var eventId in SoundEvents.All)
        {
            Assert.NotEmpty(result.Data!.Effects[eventId]);
        }
    }

    [Fact]
    public void RealFile_HasTheIssueValues()
    {
        var data = Real;

        Assert.Equal("res://assets/audio/", data.Folder);
        Assert.Equal(1.5, data.CrossfadeSeconds);
        Assert.Equal("chefe", data.BossMusic);
        Assert.Equal(new ZoneSound("caca-tharn", "campo"), data.Default);
        Assert.Equal(new ZoneSound("login", null), data.Zones["login"]);
        Assert.Equal(new ZoneSound("vila", "vila"), data.Zones["vila-de-tharn"]);
    }

    [Fact]
    public void FileFor_PicksTheVariationByRoll()
    {
        var data = Real;
        var files = data.Effects[SoundEvents.Step];

        Assert.Equal(files[0], data.FileFor(SoundEvents.Step, 0));
        Assert.Equal(files[1], data.FileFor(SoundEvents.Step, 1));
        Assert.Equal(files[0], data.FileFor(SoundEvents.Step, files.Count));
        Assert.Equal(files[files.Count - 1], data.FileFor(SoundEvents.Step, -1));
        Assert.Null(data.FileFor("nao-existe", 0));
    }

    [Fact]
    public void PathOf_JoinsTheFolder()
    {
        Assert.Equal("res://assets/audio/musica/vila.ogg", Real.PathOf("musica/vila.ogg"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ nao e json")]
    [InlineData("[]")]
    public void InvalidText_IsAnError(string? text)
    {
        var result = SoundDataParser.Parse(text);

        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData("assets/audio/")]
    [InlineData("res://assets/audio")]
    public void Folder_NeedsResPrefixAndTrailingSlash(string folder)
    {
        var json = Mutate(root => root["pasta"] = folder);

        AssertError(json, "'pasta'");
    }

    [Fact]
    public void MissingEvent_IsAnError()
    {
        var json = Mutate(root => root["efeitos"]!.AsObject().Remove(SoundEvents.Error));

        AssertError(json, $"'{SoundEvents.Error}'");
    }

    [Fact]
    public void EventWithoutFiles_IsAnError()
    {
        var json = Mutate(root => root["efeitos"]![SoundEvents.Loot] = new JsonArray());

        AssertError(json, $"'{SoundEvents.Loot}'");
    }

    [Fact]
    public void UnknownEvent_IsAnError()
    {
        var json = Mutate(root => root["efeitos"]!["golpe-cortte"] = new JsonArray("efeitos/golpe-corte-1.ogg"));

        AssertError(json, "golpe-cortte");
    }

    [Theory]
    [InlineData("../fora.ogg")]
    [InlineData("efeitos/../fora.ogg")]
    [InlineData("efeitos\\passo-1.ogg")]
    [InlineData("/efeitos/passo-1.ogg")]
    [InlineData("res://efeitos/passo-1.ogg")]
    [InlineData("efeitos/passo-1.mp3")]
    public void InvalidEffectFile_IsAnError(string file)
    {
        var json = Mutate(root => root["efeitos"]![SoundEvents.Step] = new JsonArray(file));

        AssertError(json, "'efeitos.passo'");
    }

    [Fact]
    public void MusicAndAmbient_MustBeOgg()
    {
        AssertError(Mutate(root => root["musicas"]!["vila"] = "musica/vila.wav"), "'musicas.vila'");
        AssertError(Mutate(root => root["ambientes"]!["campo"] = "ambiente/campo.wav"), "'ambientes.campo'");
    }

    [Fact]
    public void ZoneMusic_MustExist()
    {
        var json = Mutate(root => root["zonas"]!["vau-do-tharn"]!["musica"] = "nao-existe");

        AssertError(json, "'zonas.vau-do-tharn.musica'");
    }

    [Fact]
    public void ZoneAmbient_MustExistOrBeNull()
    {
        AssertError(Mutate(root => root["zonas"]!["vau-do-tharn"]!["ambiente"] = "nao-existe"), "'zonas.vau-do-tharn.ambiente'");

        var withNull = Mutate(root => root["zonas"]!["vau-do-tharn"]!["ambiente"] = null);
        var result = SoundDataParser.Parse(withNull);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.Null(result.Data!.Zones["vau-do-tharn"].Ambient);
    }

    [Fact]
    public void Default_IsRequired_AndChecked()
    {
        AssertError(Mutate(root => root.Remove("padrao")), "'padrao'");
        AssertError(Mutate(root => root["padrao"]!["musica"] = "nao-existe"), "'padrao.musica'");
        AssertError(Mutate(root => root["padrao"]!["ambiente"] = "nao-existe"), "'padrao.ambiente'");
    }

    [Fact]
    public void BossMusic_MustExist()
    {
        AssertError(Mutate(root => root["musicaDeChefe"] = "nao-existe"), "'musicaDeChefe'");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10.5)]
    public void Crossfade_MustBeAbove0AndAtMost10(double seconds)
    {
        AssertError(Mutate(root => root["crossfadeSegundos"] = seconds), "'crossfadeSegundos'");
    }

    [Fact]
    public void Crossfade_10_IsAccepted()
    {
        var result = SoundDataParser.Parse(Mutate(root => root["crossfadeSegundos"] = 10));

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
    }

    [Fact]
    public void AllErrors_AreReportedTogether()
    {
        var json = Mutate(root =>
        {
            root["pasta"] = "errado";
            root["musicaDeChefe"] = "nao-existe";
            root["crossfadeSegundos"] = 0;
        });

        var result = SoundDataParser.Parse(json);

        Assert.False(result.Success);
        Assert.True(result.Errors.Count >= 3, string.Join(Environment.NewLine, result.Errors));
    }

    private static string Mutate(Action<JsonObject> change)
    {
        var root = JsonNode.Parse(RealText)!.AsObject();
        change(root);
        return root.ToJsonString();
    }

    private static void AssertError(string json, string fragment)
    {
        var result = SoundDataParser.Parse(json);

        Assert.False(result.Success);
        Assert.Null(result.Data);
        Assert.Contains(result.Errors, e => e.Contains(fragment, StringComparison.Ordinal));
    }
}
