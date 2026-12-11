using CtrlSmart.Agent.Service.CommandLine;

namespace CtrlSmart.Agent.Service.Tests.CommandLine;

public sealed class AgentCommandLineParserTests
{
    [Fact]
    public void Parse_NoArguments_RunsWithDefaultDataDirectory()
    {
        var command = Assert.IsType<RunCommand>(AgentCommandLineParser.Parse([]));

        Assert.Null(command.DevDataDirectory);
    }

    [Fact]
    public void Parse_DevDataDir_RunsInDevMode()
    {
        var command = Assert.IsType<RunCommand>(AgentCommandLineParser.Parse(["--dev-data-dir", @"C:\dev"]));

        Assert.Equal(@"C:\dev", command.DevDataDirectory);
    }

    [Fact]
    public void Parse_Enroll_ReadsUrlTokenAndForce()
    {
        var command = Assert.IsType<EnrollCommand>(AgentCommandLineParser.Parse(
            ["enroll", "--server-url", "https://agent.example.com", "--token", " abc ", "--force"]));

        Assert.Equal(new Uri("https://agent.example.com"), command.ServerUrl);
        Assert.Equal("abc", command.EnrollmentToken);
        Assert.True(command.Force);
        Assert.False(command.KeepExisting);
    }

    [Fact]
    public void Parse_EnrollKeepExisting_ReadsTheFlag()
    {
        var command = Assert.IsType<EnrollCommand>(AgentCommandLineParser.Parse(
            ["enroll", "--keep-existing", "--server-url", "https://agent.example.com", "--token", "abc"]));

        Assert.True(command.KeepExisting);
        Assert.False(command.Force);
    }

    [Fact]
    public void Parse_EnrollWithInstallerPath_AllowsAnEmptyToken()
    {
        // As the MSI runs it when the token is in its file name and ENROLLMENTTOKEN is empty.
        var command = Assert.IsType<EnrollCommand>(AgentCommandLineParser.Parse(
        [
            "enroll", "--keep-existing", "--server-url", "https://agent.example.com", "--token", "",
            "--installer-path", @"C:\Downloads\CtrlSmart.Agent-0.1.0-x64_abc.msi",
        ]));

        Assert.Equal(string.Empty, command.EnrollmentToken);
        Assert.Equal(@"C:\Downloads\CtrlSmart.Agent-0.1.0-x64_abc.msi", command.InstallerPath);
    }

    [Fact]
    public void Parse_EnrollWithAnEmptyTokenAndNoInstallerPath_IsAUsageError()
    {
        Assert.IsType<UsageError>(AgentCommandLineParser.Parse(
            ["enroll", "--server-url", "https://agent.example.com", "--token", " "]));
    }

    [Fact]
    public void EnrollCommand_ToString_HidesTheTokenAndTheInstallerPath()
    {
        var command = new EnrollCommand(
            new Uri("https://agent.example.com"), "plain-token", Force: false, InstallerPath: @"C:\CtrlSmart.Agent-0.1.0-x64_secret-in-name.msi");

        Assert.DoesNotContain("plain-token", command.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secret-in-name", command.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("enroll --token abc")]
    [InlineData("enroll --server-url not-a-url --token abc")]
    [InlineData("enroll --server-url https://agent.example.com")]
    [InlineData("--token abc")]
    [InlineData("--keep-existing")]
    [InlineData("--installer-path x.msi")]
    [InlineData("enroll --server-url https://agent.example.com --token abc --force --keep-existing")]
    [InlineData("--dev-data-dir")]
    [InlineData("--unknown")]
    public void Parse_BadArguments_ReturnsUsageError(string commandLine)
    {
        Assert.IsType<UsageError>(AgentCommandLineParser.Parse(commandLine.Split(' ')));
    }
}
