using System.ComponentModel;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Sessions;

/// <summary>
/// Runs <c>session.command</c> (ADR-0012) for the active session, only while the technician has
/// control: the server checks that too, and this agent does not trust it alone. <c>lock</c> must
/// run in the user's session, so it goes to the helper; the rest need LocalSystem and run here.
/// </summary>
internal sealed partial class SessionCommandRunner(IMachineCommands machine, ILogger<SessionCommandRunner> logger)
{
    /// <summary>Runs the command in <paramref name="envelope"/> for <paramref name="session"/>.</summary>
    public Task RunAsync(HelperSession session, Envelope envelope, SessionCommandPayload payload, CancellationToken cancellationToken)
    {
        if (!payload.IsValid || !session.ControlEnabled)
        {
            LogIgnored(logger, session.SessionId, payload.Command, session.ControlEnabled);
            return Task.CompletedTask;
        }

        LogRunning(logger, session.SessionId, payload.Command);
        if (payload.Command == SessionCommands.Lock)
        {
            return session.ForwardToHelperAsync(envelope, cancellationToken);
        }

        try
        {
            RunHere(payload.Command, session.SessionId);
        }
        catch (Win32Exception exception)
        {
            LogFailed(logger, session.SessionId, payload.Command, exception.NativeErrorCode, exception.Message);
        }

        return Task.CompletedTask;
    }

    private void RunHere(string command, Guid sessionId)
    {
        switch (command)
        {
            case SessionCommands.CtrlAltDel:
                machine.SendCtrlAltDel();
                break;
            case SessionCommands.SignOut when !machine.SignOutConsoleUser():
                LogNobodySignedIn(logger, sessionId);
                break;
            case SessionCommands.SignOut:
                break;
            case SessionCommands.Restart:
                machine.Restart();
                break;
            case SessionCommands.ShutDown:
                machine.ShutDown();
                break;
            default:
                throw new InvalidOperationException($"IsValid let through the command '{command}'.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId}: running {Command} for the technician")]
    private static partial void LogRunning(ILogger logger, Guid sessionId, string command);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: {Command} ignored (control on: {ControlEnabled})")]
    private static partial void LogIgnored(ILogger logger, Guid sessionId, string command, bool controlEnabled);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: {Command} failed (error {ErrorCode}: {Message})")]
    private static partial void LogFailed(ILogger logger, Guid sessionId, string command, int errorCode, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: sign out skipped, nobody is signed in to the console")]
    private static partial void LogNobodySignedIn(ILogger logger, Guid sessionId);
}
