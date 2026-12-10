using System.ComponentModel;
using CtrlSmart.Agent.Core.Ipc;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Hosting;
using CtrlSmart.Agent.Windows.Files;
using CtrlSmart.Agent.Windows.Pipes;
using CtrlSmart.Agent.Windows.Processes;
using CtrlSmart.Agent.Windows.Sessions;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Sessions;

/// <summary>
/// Launches <c>CtrlSmart.Agent.Desktop.exe</c> into the signed-in console session (or, in dev
/// mode, as a child process) and accepts its pipe connection (brief §8.4, §8.5).
/// </summary>
internal sealed partial class WindowsHelperLauncher(
    AgentEnvironment environment,
    ILogger<WindowsHelperLauncher> logger) : IHelperLauncher
{
    /// <summary>How long the helper has to start and connect (brief §8.2: 10 s for ready).</summary>
    internal static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    /// <inheritdoc />
    public async Task<HelperLaunchResult> LaunchAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        uint? targetSession = null;
        if (!environment.IsDevMode)
        {
            targetSession = ConsoleSession.SignedInSessionId();
            if (targetSession is null)
            {
                LogNoSignedInUser(logger, sessionId);
                return new HelperNotLaunched(SessionRejectedReasons.NoInteractiveSession);
            }
        }

        var pipeName = HelperPipe.NewName(sessionId);
        var pipe = HelperPipe.CreateServer(
            pipeName,
            environment.IsDevMode ? FileAccessPolicy.CurrentUserOnly : FileAccessPolicy.SystemOnly);
        LaunchedProcess process;
        try
        {
            var arguments = new HelperCommandLine(pipeName, sessionId, environment.Paths.LogsDirectory).Format();
            process = ProcessLauncher.Launch(environment.HelperPath, arguments, targetSession);
        }
        catch (Win32Exception exception)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            LogLaunchFailed(logger, sessionId, exception.Message);
            return new HelperNotLaunched(SessionRejectedReasons.HelperFailed);
        }

        LogLaunched(logger, sessionId, process.ProcessId, targetSession);
        return await AcceptConnectionAsync(sessionId, pipe, process, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HelperLaunchResult> AcceptConnectionAsync(
        Guid sessionId,
        System.IO.Pipes.NamedPipeServerStream pipe,
        LaunchedProcess process,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ConnectTimeout);
        var connected = pipe.WaitForConnectionAsync(timeout.Token);
        var exited = process.WaitForExitAsync(timeout.Token);
        try
        {
            // If the helper dies before connecting, stop waiting at once.
            if (await Task.WhenAny(connected, exited).ConfigureAwait(false) == connected)
            {
                await connected.ConfigureAwait(false);
                if (HelperPipe.ClientProcessId(pipe) == process.ProcessId)
                {
                    return new HelperLaunched(new HelperConnection(pipe, process));
                }

                LogUnexpectedClient(logger, sessionId);
            }
            else
            {
                LogExitedBeforeConnecting(logger, sessionId);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogConnectTimedOut(logger, sessionId, ConnectTimeout.TotalSeconds);
        }

        await timeout.CancelAsync().ConfigureAwait(false);
        await Task.WhenAll(connected, exited).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await new HelperConnection(pipe, process).DisposeAsync().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return new HelperNotLaunched(SessionRejectedReasons.HelperFailed);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId}: no user is signed in at the console")]
    private static partial void LogNoSignedInUser(ILogger logger, Guid sessionId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Session {SessionId}: launching the helper failed: {Reason}")]
    private static partial void LogLaunchFailed(ILogger logger, Guid sessionId, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId}: helper started (pid {ProcessId}, console session {ConsoleSession})")]
    private static partial void LogLaunched(ILogger logger, Guid sessionId, int processId, uint? consoleSession);

    [LoggerMessage(Level = LogLevel.Error, Message = "Session {SessionId}: a process other than the helper connected to its pipe; refusing")]
    private static partial void LogUnexpectedClient(ILogger logger, Guid sessionId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Session {SessionId}: the helper exited before connecting")]
    private static partial void LogExitedBeforeConnecting(ILogger logger, Guid sessionId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Session {SessionId}: the helper did not connect within {Seconds} s")]
    private static partial void LogConnectTimedOut(ILogger logger, Guid sessionId, double seconds);
}
