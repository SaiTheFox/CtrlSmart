using System.ComponentModel;
using CtrlSmart.Agent.Desktop.Input;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Windows.Indicator;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Desktop.Session;

/// <summary>
/// Applies <c>session.control</c> (ADR-0009): switches the viewer's input on or off and keeps the
/// endpoint's notice honest about it ("is viewing" or "is controlling"). Also runs the one
/// <c>session.command</c> that belongs in the user's session, <c>lock</c> (ADR-0012), only while
/// control is on; the service runs the others.
/// </summary>
internal sealed partial class SessionControl(
    RemoteInput input, ISessionIndicator indicator, Technician technician, Action lockSession, ILogger logger)
{
    private bool _controlling;

    /// <summary>The indicator text for <paramref name="technician"/>.</summary>
    public static string IndicatorText(Technician technician, bool controlling) =>
        $"{technician.DisplayName} ({technician.Email}) is {(controlling ? "controlling" : "viewing")} this screen";

    /// <summary>Switches control on or off.</summary>
    public void Apply(bool enabled)
    {
        _controlling = enabled;
        input.SetEnabled(enabled);
        indicator.SetMessage(IndicatorText(technician, enabled));
    }

    /// <summary>Runs a command the service passed on.</summary>
    public void Run(SessionCommandPayload command)
    {
        if (!_controlling || command.Command != SessionCommands.Lock)
        {
            LogCommandIgnored(logger, command.Command, _controlling);
            return;
        }

        try
        {
            lockSession();
            LogLocked(logger);
        }
        catch (Win32Exception exception)
        {
            LogLockFailed(logger, exception.NativeErrorCode);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Locked the session for the technician")]
    private static partial void LogLocked(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Locking the session failed (error {ErrorCode})")]
    private static partial void LogLockFailed(ILogger logger, int errorCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Command {Command} ignored (control on: {Controlling})")]
    private static partial void LogCommandIgnored(ILogger logger, string command, bool controlling);
}
