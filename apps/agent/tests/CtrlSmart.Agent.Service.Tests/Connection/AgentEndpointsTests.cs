using CtrlSmart.Agent.Service.Connection;

namespace CtrlSmart.Agent.Service.Tests.Connection;

public sealed class AgentEndpointsTests
{
    [Theory]
    [InlineData("https://agent.example.com", "wss://agent.example.com/agent/v1/connect")]
    [InlineData("https://example.com/base", "wss://example.com/base/agent/v1/connect")]
    [InlineData("http://localhost:8787/", "ws://localhost:8787/agent/v1/connect")]
    public void Connect_UsesTheWebSocketScheme(string serverUrl, string expected)
    {
        Assert.Equal(new Uri(expected), AgentEndpoints.Connect(new Uri(serverUrl)));
    }

    [Fact]
    public void Enroll_AppendsThePath()
    {
        Assert.Equal(
            new Uri("https://agent.example.com/agent/v1/enroll"),
            AgentEndpoints.Enroll(new Uri("https://agent.example.com")));
    }
}
