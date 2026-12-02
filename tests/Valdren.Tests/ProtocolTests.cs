using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsFifteen()
    {
        Assert.Equal(15, Protocol.Version);
    }
}
