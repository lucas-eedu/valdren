using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTwentyTwo()
    {
        Assert.Equal(22, Protocol.Version);
    }
}
