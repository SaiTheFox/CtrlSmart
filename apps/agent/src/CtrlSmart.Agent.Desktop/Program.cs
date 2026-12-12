using CtrlSmart.Agent.Core.Ipc;
using CtrlSmart.Agent.Core.Logging;
using CtrlSmart.Agent.Desktop.Input;
using CtrlSmart.Agent.Desktop.Ipc;
using CtrlSmart.Agent.Desktop.Session;
using CtrlSmart.Agent.Desktop.Streaming;
using CtrlSmart.Agent.Desktop.Transport;
using CtrlSmart.Agent.Windows.Desktops;
using CtrlSmart.Agent.Windows.Indicator;
using CtrlSmart.Agent.Windows.Sessions;
using Microsoft.Extensions.Logging;
using Serilog.Extensions.Logging;

// The desktop helper (brief §8.3): started by the service in the signed-in user's session for
// one remote session, connected back over a private pipe, gone when the session ends.
const int ExitOk = 0;
const int ExitFailed = 1;
const int ExitUsage = 2;

if (HelperCommandLine.Parse(args) is not { } commandLine)
{
    // No console to print to; the service logs the exit code.
    return ExitUsage;
}

using var serilog = AgentLogging.CreateLogger(commandLine.LogDirectory, "desktop", writeToConsole: false);
using var loggerFactory = new SerilogLoggerFactory(serilog);
var logger = loggerFactory.CreateLogger("CtrlSmart.Agent.Desktop");
try
{
    await using var pipe = await ServicePipe.ConnectAsync(commandLine.PipeName, CancellationToken.None);
    using var inputThread = new InputDesktopThread("Remote input");
    var parts = new SessionParts(
        ShowIndicator: async (text, cancellationToken) => await SessionIndicatorWindow.ShowAsync(text, cancellationToken),
        CreateStreamer: () => ScreenStreamer.ForPrimaryDisplay(loggerFactory.CreateLogger<ScreenStreamer>()),
        CreateTransport: iceServers => new SipSorceryTransport(iceServers, loggerFactory.CreateLogger<SipSorceryTransport>()),
        Injector: new WindowsInputInjector(inputThread),
        LockSession: WorkstationLock.Lock);
    var session = new ScreenSession(commandLine.SessionId, pipe, parts, SessionTimeouts.Default, logger);
    return await session.RunAsync(CancellationToken.None) ? ExitOk : ExitFailed;
}
catch (Exception exception)
{
    // Top of the process: whatever failed, record it before exiting so the session can be diagnosed.
    serilog.Error(exception, "Session {SessionId}: the helper failed", commandLine.SessionId);
    return ExitFailed;
}
