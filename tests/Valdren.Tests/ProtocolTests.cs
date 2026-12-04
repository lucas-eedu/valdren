using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTwentyThree()
    {
        Assert.Equal(23, Protocol.Version);
    }
}
