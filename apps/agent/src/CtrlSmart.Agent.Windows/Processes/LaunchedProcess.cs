using System.Diagnostics;

namespace CtrlSmart.Agent.Windows.Processes;

/// <summary>
/// A process started by <see cref="ProcessLauncher"/>, inside its own kill-on-close job.
/// Disposing it terminates the process if it is still running.
/// </summary>
public sealed class LaunchedProcess : IDisposable
{
    /// <summary>Exit code reported when the agent terminates the helper.</summary>
    public const uint TerminatedExitCode = 1;

    private readonly KillOnCloseJob _job;
    private readonly Process _process;

    internal LaunchedProcess(KillOnCloseJob job, Process process)
    {
        _job = job;
        _process = process;
    }

    /// <summary>The process id, used to check who connects to the helper pipe.</summary>
    public int ProcessId => _process.Id;

    /// <summary>True once the process has exited.</summary>
    public bool HasExited => _process.HasExited;

    /// <summary>Completes when the process exits.</summary>
    public Task WaitForExitAsync(CancellationToken cancellationToken) => _process.WaitForExitAsync(cancellationToken);

    /// <summary>Terminates the process (and anything it started) immediately.</summary>
    public void Kill() => _job.Terminate(TerminatedExitCode);

    /// <inheritdoc />
    public void Dispose()
    {
        _job.Dispose();
        _process.Dispose();
    }
}
