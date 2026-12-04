using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTwentyFive()
    {
        Assert.Equal(25, Protocol.Version);
    }
}
