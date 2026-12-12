using Windows.Win32;

namespace CtrlSmart.Agent.Windows.Sessions;

/// <summary>
/// Sends the secure attention sequence: what pressing Ctrl+Alt+Del does (ADR-0012). Windows only
/// lets a service do this, and only while the SoftwareSASGeneration policy allows services, which
/// the MSI turns on when nobody has configured it.
/// </summary>
public static class SecureAttention
{
    /// <summary>
    /// Shows the Windows security screen on the console. Windows reports no result: when the
    /// policy forbids it, nothing happens.
    /// </summary>
    public static void SendCtrlAltDel() => PInvoke.SendSAS(AsUser: false);
}
