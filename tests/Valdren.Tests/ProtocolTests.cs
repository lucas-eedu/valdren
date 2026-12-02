using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsNine()
    {
        Assert.Equal(9, Protocol.Version);
    }
}
