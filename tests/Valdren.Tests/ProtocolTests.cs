using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTwentyOne()
    {
        Assert.Equal(21, Protocol.Version);
    }
}
