using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTen()
    {
        Assert.Equal(10, Protocol.Version);
    }
}
