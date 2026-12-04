using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTwentySix()
    {
        Assert.Equal(26, Protocol.Version);
    }
}
