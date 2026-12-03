using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTwenty()
    {
        Assert.Equal(20, Protocol.Version);
    }
}
