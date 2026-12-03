using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsNineteen()
    {
        Assert.Equal(19, Protocol.Version);
    }
}
