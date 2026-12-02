using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsThirteen()
    {
        Assert.Equal(13, Protocol.Version);
    }
}
