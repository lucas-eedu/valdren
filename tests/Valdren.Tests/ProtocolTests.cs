using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsSixteen()
    {
        Assert.Equal(16, Protocol.Version);
    }
}
