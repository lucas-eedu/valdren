using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsTwelve()
    {
        Assert.Equal(12, Protocol.Version);
    }
}
