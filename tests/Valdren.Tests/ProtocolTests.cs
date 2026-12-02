using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsThree()
    {
        Assert.Equal(3, Protocol.Version);
    }
}
