using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTwo()
    {
        Assert.Equal(2, Protocol.Version);
    }
}
