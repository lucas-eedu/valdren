using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsEleven()
    {
        Assert.Equal(11, Protocol.Version);
    }
}
