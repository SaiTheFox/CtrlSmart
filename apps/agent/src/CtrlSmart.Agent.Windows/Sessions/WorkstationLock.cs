using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;

namespace CtrlSmart.Agent.Windows.Sessions;

/// <summary>Locks the session the calling process runs in (ADR-0012). Called by the helper, which runs in it.</summary>
public static class WorkstationLock
{
    /// <summary>Locks the session, as Windows+L does.</summary>
    /// <exception cref="Win32Exception">Windows refused (the caller is not on the interactive desktop).</exception>
    public static void Lock()
    {
        if (!PInvoke.LockWorkStation())
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "LockWorkStation failed.");
        }
    }
}
