using CtrlSmart.Agent.Windows.Processes;

namespace CtrlSmart.Agent.Windows.Tests.Processes;

public sealed class ProcessLauncherTests
{
    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Launch_InOwnSession_RunsTheProcess()
    {
        using var process = ProcessLauncher.Launch(Cmd, "/c exit 0", targetSessionId: null);

        await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(ExitTimeout, TestContext.Current.CancellationToken);

        Assert.True(process.HasExited);
    }

    [Fact]
    public async Task Kill_EndsAProcessThatWouldKeepRunning()
    {
        using var process = ProcessLauncher.Launch(Cmd, "/c ping -n 60 127.0.0.1 >nul", targetSessionId: null);
        Assert.False(process.HasExited);

        process.Kill();

        await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(ExitTimeout, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Dispose_ClosesTheJobAndEndsTheProcess()
    {
        var process = ProcessLauncher.Launch(Cmd, "/c ping -n 60 127.0.0.1 >nul", targetSessionId: null);
        using var observer = System.Diagnostics.Process.GetProcessById(process.ProcessId);

        process.Dispose();

        await observer.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(ExitTimeout, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Launch_MissingExecutable_Throws()
    {
        Assert.Throws<System.ComponentModel.Win32Exception>(
            () => ProcessLauncher.Launch(@"C:\does-not-exist\helper.exe", string.Empty, targetSessionId: null));
    }
}
