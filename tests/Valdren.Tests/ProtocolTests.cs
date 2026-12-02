using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsFour()
    {
        Assert.Equal(4, Protocol.Version);
    }
}
