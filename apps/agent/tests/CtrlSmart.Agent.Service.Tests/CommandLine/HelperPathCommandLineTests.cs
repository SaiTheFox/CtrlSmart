using CtrlSmart.Agent.Service.CommandLine;

namespace CtrlSmart.Agent.Service.Tests.CommandLine;

public sealed class HelperPathCommandLineTests
{
    [Fact]
    public void Parse_HelperPathWithDevDataDir_IsAccepted()
    {
        var command = AgentCommandLineParser.Parse(["--dev-data-dir", "dev", "--helper-path", @"C:\h\helper.exe"]);

        Assert.Equal(@"C:\h\helper.exe", Assert.IsType<RunCommand>(command).HelperPath);
    }

    [Fact]
    public void Parse_HelperPathWithoutDevDataDir_IsAUsageError()
    {
        Assert.IsType<UsageError>(AgentCommandLineParser.Parse(["--helper-path", @"C:\h\helper.exe"]));
    }

    [Fact]
    public void Parse_HelperPathWithEnroll_IsAUsageError()
    {
        var command = AgentCommandLineParser.Parse(
            ["enroll", "--server-url", "https://agent.example.com", "--token", "t", "--helper-path", @"C:\h.exe"]);

        Assert.IsType<UsageError>(command);
    }
}
