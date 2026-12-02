using Valdren.Server.Network;

namespace Valdren.Tests;

public class ServerOptionsTests
{
    [Fact]
    public void Defaults_AreProvisionalValuesFromTheIssue()
    {
        var options = new ServerOptions();

        Assert.Equal(7700, options.Port);
        Assert.Equal(200, options.MaxConnections);
        Assert.Null(options.Validate());
    }

    [Fact]
    public void TryParse_NoArguments_UsesDefaults()
    {
        Assert.True(ServerOptions.TryParse([], out var options, out var error));

        Assert.Null(error);
        Assert.Equal(new ServerOptions(), options);
    }

    [Fact]
    public void TryParse_SeparateValues_Overrides()
    {
        Assert.True(ServerOptions.TryParse(["--port", "7701", "--max-connections", "50"], out var options, out _));

        Assert.NotNull(options);
        Assert.Equal(7701, options.Port);
        Assert.Equal(50, options.MaxConnections);
    }

    [Fact]
    public void TryParse_EqualsForm_Overrides()
    {
        Assert.True(ServerOptions.TryParse(["--max-connections=3", "--port=0"], out var options, out _));

        Assert.NotNull(options);
        Assert.Equal(0, options.Port);
        Assert.Equal(3, options.MaxConnections);
    }

    [Theory]
    [InlineData("--port", "65536")]
    [InlineData("--port", "-1")]
    [InlineData("--port", "abc")]
    [InlineData("--port", "")]
    [InlineData("--max-connections", "0")]
    [InlineData("--max-connections", "-5")]
    [InlineData("--max-connections", "99999999999")]
    public void TryParse_InvalidValue_IsRejectedWithMessage(string name, string value)
    {
        Assert.False(ServerOptions.TryParse([name, value], out var options, out var error));

        Assert.Null(options);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void TryParse_MissingValue_IsRejected()
    {
        Assert.False(ServerOptions.TryParse(["--port"], out var options, out var error));

        Assert.Null(options);
        Assert.Contains("sem valor", error);
    }

    [Fact]
    public void TryParse_UnknownArgument_IsRejected()
    {
        Assert.False(ServerOptions.TryParse(["--porta", "7701"], out var options, out var error));

        Assert.Null(options);
        Assert.Contains("desconhecido", error);
    }

    [Fact]
    public void TryParse_RepeatedArgument_IsRejected()
    {
        Assert.False(ServerOptions.TryParse(["--port", "1", "--port", "2"], out _, out var error));

        Assert.Contains("mais de uma vez", error);
    }

    [Fact]
    public void Validate_OutOfRange_ReturnsMessage()
    {
        Assert.Contains("porta", new ServerOptions { Port = 70000 }.Validate());
        Assert.Contains("limite", new ServerOptions { MaxConnections = 0 }.Validate());
    }
}
