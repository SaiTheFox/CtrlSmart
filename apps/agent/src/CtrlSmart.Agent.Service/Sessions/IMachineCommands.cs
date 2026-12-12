using CtrlSmart.Agent.Windows.Power;
using CtrlSmart.Agent.Windows.Sessions;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Sessions;

/// <summary>
/// The <c>session.command</c> actions only the service can take (ADR-0012). Behind an interface
/// so tests, and development mode, never restart the machine they run on. Each method throws
/// <see cref="System.ComponentModel.Win32Exception"/> when Windows refuses.
/// </summary>
internal interface IMachineCommands
{
    /// <summary>Shows the Windows security screen on the console.</summary>
    void SendCtrlAltDel();

    /// <summary>Signs out the console session's user. False when nobody is signed in to the console.</summary>
    bool SignOutConsoleUser();

    /// <summary>Restarts the machine, closing apps without saving.</summary>
    void Restart();

    /// <summary>Shuts the machine down, closing apps without saving.</summary>
    void ShutDown();
}

/// <summary>The real actions, for the installed service running as LocalSystem.</summary>
internal sealed class WindowsMachineCommands : IMachineCommands
{
    /// <inheritdoc />
    public void SendCtrlAltDel() => SecureAttention.SendCtrlAltDel();

    /// <inheritdoc />
    public bool SignOutConsoleUser()
    {
        if (ConsoleSession.SignedInSessionId() is not { } sessionId)
        {
            return false;
        }

        MachinePower.SignOut(sessionId);
        return true;
    }

    /// <inheritdoc />
    public void Restart() => MachinePower.Restart();

    /// <inheritdoc />
    public void ShutDown() => MachinePower.ShutDown();
}

/// <summary>
/// Development mode runs on the developer's own PC as the developer, so the actions are logged,
/// not taken: trying the toolbar must not sign them out or shut their machine down.
/// </summary>
internal sealed partial class LoggedMachineCommands(ILogger<LoggedMachineCommands> logger) : IMachineCommands
{
    /// <inheritdoc />
    public void SendCtrlAltDel() => LogSkipped(logger, "Ctrl+Alt+Del");

    /// <inheritdoc />
    public bool SignOutConsoleUser()
    {
        LogSkipped(logger, "sign out");
        return true;
    }

    /// <inheritdoc />
    public void Restart() => LogSkipped(logger, "restart");

    /// <inheritdoc />
    public void ShutDown() => LogSkipped(logger, "shut down");

    [LoggerMessage(Level = LogLevel.Warning, Message = "Development mode: {Command} not run on this PC")]
    private static partial void LogSkipped(ILogger logger, string command);
}
