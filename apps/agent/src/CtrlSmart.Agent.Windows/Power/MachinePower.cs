using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Shutdown;

namespace CtrlSmart.Agent.Windows.Power;

/// <summary>
/// Restarts or shuts down the machine, or signs a session out, for the technician's session
/// commands (ADR-0012). Needs LocalSystem: the service calls it, never the helper.
/// </summary>
public static class MachinePower
{
    /// <summary><c>WTS_CURRENT_SERVER_HANDLE</c>: the local machine.</summary>
    private static readonly HANDLE WtsCurrentServer = HANDLE.Null;

    /// <summary>Shown to anyone signed in while Windows closes their apps.</summary>
    private const string ShutdownMessage = "A CtrlSmart technician is restarting or shutting down this computer.";

    /// <summary>
    /// Every session's apps are closed without asking (the technician confirmed that), and
    /// without SHUTDOWN_FORCE_OTHERS the call fails while anyone else is signed in.
    /// </summary>
    private const SHUTDOWN_FLAGS ForceFlags = SHUTDOWN_FLAGS.SHUTDOWN_FORCE_OTHERS | SHUTDOWN_FLAGS.SHUTDOWN_FORCE_SELF;

    /// <summary>Recorded in the system event log as the reason: other, planned.</summary>
    private const SHUTDOWN_REASON Reason =
        SHUTDOWN_REASON.SHTDN_REASON_MAJOR_OTHER | SHUTDOWN_REASON.SHTDN_REASON_MINOR_OTHER | SHUTDOWN_REASON.SHTDN_REASON_FLAG_PLANNED;

    /// <summary>Restarts the machine now, closing every app without saving.</summary>
    /// <exception cref="Win32Exception">Windows refused.</exception>
    public static void Restart() => Shutdown(SHUTDOWN_FLAGS.SHUTDOWN_RESTART);

    /// <summary>Shuts the machine down now, closing every app without saving.</summary>
    /// <exception cref="Win32Exception">Windows refused.</exception>
    public static void ShutDown() => Shutdown(SHUTDOWN_FLAGS.SHUTDOWN_POWEROFF);

    /// <summary>Signs out the user of <paramref name="sessionId"/>; their apps close without saving.</summary>
    /// <exception cref="Win32Exception">Windows refused.</exception>
    public static void SignOut(uint sessionId)
    {
        if (!PInvoke.WTSLogoffSession(WtsCurrentServer, sessionId, bWait: false))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "WTSLogoffSession failed.");
        }
    }

    private static unsafe void Shutdown(SHUTDOWN_FLAGS action)
    {
        EnableShutdownPrivilege();
        uint error;
        fixed (char* message = ShutdownMessage)
        {
            error = PInvoke.InitiateShutdown(default, new PWSTR(message), dwGracePeriod: 0, action | ForceFlags, Reason);
        }

        if (error != (uint)WIN32_ERROR.ERROR_SUCCESS)
        {
            throw new Win32Exception((int)error, "InitiateShutdown failed.");
        }
    }

    /// <summary>LocalSystem holds SeShutdownPrivilege, but disabled until it asks for it.</summary>
    private static unsafe void EnableShutdownPrivilege()
    {
        using var currentProcess = new SafeProcessHandle(PInvoke.GetCurrentProcess(), ownsHandle: false);
        if (!PInvoke.OpenProcessToken(currentProcess, TOKEN_ACCESS_MASK.TOKEN_ADJUST_PRIVILEGES | TOKEN_ACCESS_MASK.TOKEN_QUERY, out var token))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "OpenProcessToken failed.");
        }

        using (token)
        {
            if (!PInvoke.LookupPrivilegeValue(null, PInvoke.SE_SHUTDOWN_NAME, out var luid))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "LookupPrivilegeValue failed.");
            }

            var privileges = new TOKEN_PRIVILEGES { PrivilegeCount = 1 };
            privileges.Privileges[0] = new LUID_AND_ATTRIBUTES { Luid = luid, Attributes = TOKEN_PRIVILEGES_ATTRIBUTES.SE_PRIVILEGE_ENABLED };

            // TOKEN_PRIVILEGES has a variable length, so only the raw-handle overload exists:
            // keep the SafeHandle referenced while its handle is in use.
            var referenced = false;
            token.DangerousAddRef(ref referenced);
            try
            {
                // Succeeds even when the token lacks the privilege; only the last error says so.
                if (!PInvoke.AdjustTokenPrivileges((HANDLE)token.DangerousGetHandle(), false, &privileges, 0, null, null)
                    || Marshal.GetLastPInvokeError() == (int)WIN32_ERROR.ERROR_NOT_ALL_ASSIGNED)
                {
                    throw new Win32Exception(Marshal.GetLastPInvokeError(), "Enabling SeShutdownPrivilege failed.");
                }
            }
            finally
            {
                if (referenced)
                {
                    token.DangerousRelease();
                }
            }
        }
    }
}
