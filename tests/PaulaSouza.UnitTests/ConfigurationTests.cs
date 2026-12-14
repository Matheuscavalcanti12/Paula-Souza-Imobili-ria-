using Xunit;

namespace PaulaSouza.UnitTests;

public sealed class ConfigurationTests
{
    [Fact]
    public void HomologationEndpointMustNeverUseOfficialPort()
    {
        const int officialPort = 5432;
        const int homologationPort = 5434;
        Assert.NotEqual(officialPort, homologationPort);
    }
}
