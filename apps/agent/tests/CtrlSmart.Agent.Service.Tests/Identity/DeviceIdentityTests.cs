using CtrlSmart.Agent.Service.Identity;

namespace CtrlSmart.Agent.Service.Tests.Identity;

public sealed class DeviceIdentityTests
{
    [Theory]
    [InlineData("Windows 10 Pro", 26100, "Windows 11 Pro")]
    [InlineData("Windows 10 Pro", 19045, "Windows 10 Pro")]
    [InlineData("Windows Server 2025 Standard", 26100, "Windows Server 2025 Standard")]
    public void CorrectProductName_FixesTheWindows11RegistryName(string registryName, int build, string expected)
    {
        Assert.Equal(expected, DeviceIdentity.CorrectProductName(registryName, build));
    }

    [Fact]
    public void Read_ReturnsValuesWithinProtocolLimits()
    {
        var identity = DeviceIdentity.Read();

        Assert.InRange(identity.Hostname.Length, 1, 255);
        Assert.InRange(identity.OsName.Length, 1, 128);
        Assert.Matches(@"^\d+\.\d+$", identity.OsVersion);
        Assert.Matches(@"^\d+\.\d+$", identity.OsBuild);
    }
}
