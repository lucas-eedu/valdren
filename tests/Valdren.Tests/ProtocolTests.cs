using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsFive()
    {
        Assert.Equal(5, Protocol.Version);
    }
}
