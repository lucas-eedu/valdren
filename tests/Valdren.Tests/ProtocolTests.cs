using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsEighteen()
    {
        Assert.Equal(18, Protocol.Version);
    }
}
