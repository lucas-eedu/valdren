using Valdren.Shared;

namespace Valdren.Tests;

public class ProtocolTests
{
    [Fact]
    public void Version_IsEight()
    {
        Assert.Equal(8, Protocol.Version);
    }
}
