using CtrlSmart.Agent.Core.Credentials;

namespace CtrlSmart.Agent.Core.Tests.Credentials;

public sealed class DeviceCredentialsTests
{
    private static readonly DeviceCredentials Credentials =
        new(Guid.Parse("0b7c6d5e-4f3a-4b2c-9d1e-0f9a8b7c6d5e"), "not-a-real-secret");

    [Fact]
    public void ToString_NeverContainsTheSecret()
    {
        Assert.DoesNotContain("not-a-real-secret", Credentials.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("not-a-real-secret", $"{Credentials}", StringComparison.Ordinal);
    }

    [Fact]
    public void AuthorizationHeaderValue_IsBearerIdDotSecret()
    {
        Assert.Equal(
            "Bearer 0b7c6d5e-4f3a-4b2c-9d1e-0f9a8b7c6d5e.not-a-real-secret",
            Credentials.AuthorizationHeaderValue);
    }
}
