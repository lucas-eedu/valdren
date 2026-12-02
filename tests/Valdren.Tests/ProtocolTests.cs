using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsSeventeen()
    {
        Assert.Equal(17, Protocol.Version);
    }
}
