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
        Assert.True(ServerOptions.TryParse([], NoEnvironment, out var options, out var error));

        Assert.Null(error);
        Assert.Equal(new ServerOptions(), options);
    }

    private static string? NoEnvironment(string name) => null;

    private static Func<string, string?> Environment(string? databaseValue) =>
        name => name == "VALDREN_DB" ? databaseValue : null;

    [Fact]
    public void Defaults_DatabaseIsLocalComposeDatabase()
    {
        Assert.Equal(
            "Host=127.0.0.1;Port=5432;Database=valdren;Username=valdren;Password=valdren_dev",
            ServerOptions.DefaultDatabaseConnectionString);
        Assert.Equal(ServerOptions.DefaultDatabaseConnectionString, new ServerOptions().DatabaseConnectionString);
    }

    [Fact]
    public void TryParse_DbSeparateValue_Overrides()
    {
        const string connection = "Host=db;Port=6000;Database=outro;Username=u;Password=valdren_dev";

        Assert.True(ServerOptions.TryParse(["--db", connection], NoEnvironment, out var options, out _));

        Assert.NotNull(options);
        Assert.Equal(connection, options.DatabaseConnectionString);
        Assert.Equal(ServerOptions.DefaultPort, options.Port);
    }

    [Fact]
    public void TryParse_DbEqualsForm_KeepsEqualsAndSemicolonsInValue()
    {
        const string connection = "Host=db;Port=6000;Database=outro;Options=-c search_path=public";

        Assert.True(ServerOptions.TryParse(["--db=" + connection, "--port=0"], NoEnvironment, out var options, out _));

        Assert.NotNull(options);
        Assert.Equal(connection, options.DatabaseConnectionString);
        Assert.Equal(0, options.Port);
    }

    [Fact]
    public void TryParse_EnvironmentVariable_UsedWithoutDb()
    {
        const string connection = "Host=env;Database=valdren";

        Assert.True(ServerOptions.TryParse([], Environment(connection), out var options, out _));

        Assert.NotNull(options);
        Assert.Equal(connection, options.DatabaseConnectionString);
    }

    [Fact]
    public void TryParse_DbWinsOverEnvironmentVariable()
    {
        Assert.True(ServerOptions.TryParse(
            ["--db", "Host=arg"], Environment("Host=env"), out var options, out _));

        Assert.NotNull(options);
        Assert.Equal("Host=arg", options.DatabaseConnectionString);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TryParse_EmptyEnvironmentVariable_UsesDefault(string value)
    {
        Assert.True(ServerOptions.TryParse([], Environment(value), out var options, out _));

        Assert.NotNull(options);
        Assert.Equal(ServerOptions.DefaultDatabaseConnectionString, options.DatabaseConnectionString);
    }

    [Fact]
    public void TryParse_RepeatedDb_IsRejected()
    {
        Assert.False(ServerOptions.TryParse(
            ["--db", "Host=a", "--db=Host=b"], NoEnvironment, out var options, out var error));

        Assert.Null(options);
        Assert.Contains("mais de uma vez", error);
    }

    [Theory]
    [InlineData("--db", null)]
    [InlineData("--db=", null)]
    [InlineData("--db", "")]
    public void TryParse_DbWithoutValue_IsRejected(string first, string? second)
    {
        string[] args = second is null ? [first] : [first, second];

        Assert.False(ServerOptions.TryParse(args, NoEnvironment, out var options, out var error));

        Assert.Null(options);
        Assert.Equal("argumento --db sem valor.", error);
    }

    [Fact]
    public void TryParse_DbOnlySpaces_IsRejected()
    {
        Assert.False(ServerOptions.TryParse(["--db", "   "], NoEnvironment, out var options, out var error));

        Assert.Null(options);
        Assert.Contains("conexão do banco", error);
    }

    [Fact]
    public void TryParse_UnknownArgumentWithEquals_DoesNotEchoTheValue()
    {
        Assert.False(ServerOptions.TryParse(
            ["--banco=Host=a;Password=valdren_dev"], NoEnvironment, out _, out var error));

        Assert.Contains("desconhecido", error);
        Assert.DoesNotContain("valdren_dev", error);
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

    [Theory]
    [InlineData("--port")]
    [InlineData("--max-connections")]
    public void TryParse_NonNumericValue_DoesNotEchoValueInError(string name)
    {
        Assert.False(ServerOptions.TryParse([name, "--db=Host=a;Password=valdren_dev"], out var options, out var error));

        Assert.Null(options);
        Assert.False(string.IsNullOrWhiteSpace(error));
        Assert.DoesNotContain("valdren_dev", error);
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
        Assert.Contains("conexão do banco", new ServerOptions { DatabaseConnectionString = " " }.Validate());
    }
}
