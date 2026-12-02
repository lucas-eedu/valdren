using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsSix()
    {
        Assert.Equal(6, Protocol.Version);
    }
}
