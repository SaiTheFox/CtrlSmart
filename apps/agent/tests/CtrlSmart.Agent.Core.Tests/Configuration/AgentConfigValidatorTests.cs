using CtrlSmart.Agent.Core.Configuration;

namespace CtrlSmart.Agent.Core.Tests.Configuration;

public sealed class AgentConfigValidatorTests
{
    [Theory]
    [InlineData("https://agent.example.com")]
    [InlineData("https://example.com/base/")]
    [InlineData("http://localhost:8787")]
    [InlineData("http://127.0.0.1:8787")]
    public void Validate_AcceptableUrl_HasNoProblems(string url)
    {
        Assert.Empty(AgentConfigValidator.Validate(new AgentConfig(new Uri(url))));
    }

    [Theory]
    [InlineData("http://agent.example.com")]
    [InlineData("ftp://agent.example.com")]
    [InlineData("https://agent.example.com/?x=1")]
    [InlineData("https://user:pass@agent.example.com")]
    public void Validate_UnsafeUrl_ReportsAProblem(string url)
    {
        Assert.Single(AgentConfigValidator.Validate(new AgentConfig(new Uri(url))));
    }

    [Fact]
    public void Validate_UnknownLogLevel_ReportsAProblem()
    {
        var problems = AgentConfigValidator.Validate(new AgentConfig(new Uri("https://agent.example.com"), "Chatty"));

        Assert.Contains(problems, problem => problem.Contains("logLevel", StringComparison.Ordinal));
    }
}
