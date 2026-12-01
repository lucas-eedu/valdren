using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsOne()
    {
        Assert.Equal(1, Protocol.Version);
    }
}
