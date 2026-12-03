using Valdren.Shared.Interface;

namespace Valdren.Tests;

/// <summary>Texto do rodapé das telas de entrada (<see cref="ClientVersionText"/>).</summary>
public class ClientVersionTextTests
{
    [Fact]
    public void Format_ShowsClientAndProtocol()
    {
        Assert.Equal("Cliente 0.1.0 · Protocolo 18", ClientVersionText.Format("0.1.0", 18));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyVersion_BecomesQuestionMark(string version)
    {
        Assert.Equal("Cliente ? · Protocolo 18", ClientVersionText.Format(version, 18));
    }
}
