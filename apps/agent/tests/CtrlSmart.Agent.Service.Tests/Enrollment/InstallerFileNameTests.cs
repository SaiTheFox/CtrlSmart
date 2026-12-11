using CtrlSmart.Agent.Service.Enrollment;

namespace CtrlSmart.Agent.Service.Tests.Enrollment;

public sealed class InstallerFileNameTests
{
    private const string Token = "Zm9vYmFyLWJhel9xdXV4LTAxMjM0NTY3ODlhYmNkZWZn";

    [Theory]
    [InlineData($"CtrlSmart.Agent-0.1.0-x64_{Token}.msi")]
    [InlineData($@"C:\Users\pat\Downloads\CtrlSmart.Agent-0.1.0-x64_{Token}.msi")]
    [InlineData($@"C:\Users\pat\Downloads\CtrlSmart.Agent-12.3.45-x64_{Token} (1).msi")]
    [InlineData($@"D:\CtrlSmart.Agent-0.1.0-x64_{Token}(2).MSI")]
    public void TryGetToken_ReadsTheTokenFromTheFileName(string path)
    {
        Assert.Equal(Token, InstallerFileName.TryGetToken(path));
    }

    [Theory]
    [InlineData(@"C:\Downloads\CtrlSmart.Agent-0.1.0-x64.msi")]
    [InlineData(@"C:\Downloads\CtrlSmart.Agent-0.1.0-x64_copy.msi")]
    [InlineData($@"C:\Downloads\agent_{Token}.msi")]
    [InlineData($@"C:\CtrlSmart.Agent-0.1.0-x64_{Token}\setup.msi")]
    [InlineData($@"C:\Downloads\CtrlSmart.Agent-0.1.0-x64_{Token}.msi.txt")]
    [InlineData(@"C:\Windows\Installer\1a2b3c.msi")]
    public void TryGetToken_IsNullWithoutATokenInTheFileName(string path)
    {
        Assert.Null(InstallerFileName.TryGetToken(path));
    }
}
