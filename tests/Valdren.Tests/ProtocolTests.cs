using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsSeven()
    {
        Assert.Equal(7, Protocol.Version);
    }
}
