using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.RemoteDesktop;

namespace CtrlSmart.Agent.Windows.Sessions;

/// <summary>Finds the session of the physical console (brief §8.5, step 1).</summary>
public static class ConsoleSession
{
    /// <summary>What <c>WTSGetActiveConsoleSessionId</c> returns while no session is attached to the console.</summary>
    private const uint NoConsoleSession = 0xFFFFFFFF;

    /// <summary><c>WTS_CURRENT_SERVER_HANDLE</c>: the local machine.</summary>
    private static readonly HANDLE WtsCurrentServer = HANDLE.Null;

    /// <summary>
    /// The console session id when a user is signed in to it; null at the sign-in screen or
    /// during a session switch, when there is no desktop to show.
    /// </summary>
    public static uint? SignedInSessionId()
    {
        var sessionId = PInvoke.WTSGetActiveConsoleSessionId();
        return sessionId != NoConsoleSession && HasSignedInUser(sessionId) ? sessionId : null;
    }

    private static unsafe bool HasSignedInUser(uint sessionId)
    {
        PWSTR userName;
        uint byteCount;
        if (!PInvoke.WTSQuerySessionInformation(
                WtsCurrentServer,
                sessionId,
                WTS_INFO_CLASS.WTSUserName,
                &userName,
                &byteCount))
        {
            return false;
        }

        try
        {
            return userName.Length > 0;
        }
        finally
        {
            PInvoke.WTSFreeMemory(userName);
        }
    }
}
