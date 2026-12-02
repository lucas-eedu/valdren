using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsFourteen()
    {
        Assert.Equal(14, Protocol.Version);
    }
}
