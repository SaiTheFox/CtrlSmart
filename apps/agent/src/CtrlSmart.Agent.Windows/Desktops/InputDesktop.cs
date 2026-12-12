using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.StationsAndDesktops;

namespace CtrlSmart.Agent.Windows.Desktops;

/// <summary>
/// Moves the calling thread to the desktop that receives input right now: the user's desktop,
/// or the secure desktop while the Ctrl+Alt+Del screen, a UAC prompt or the lock screen shows
/// (brief M5, ADR-0012). Desktop Duplication and <c>SendInput</c> work only on that desktop.
/// Only SYSTEM can open the secure desktop; elsewhere the thread stays where it is. A thread
/// that owns windows or hooks cannot move, so only the capture and input threads use this.
/// </summary>
public static class InputDesktop
{
    /// <summary>GENERIC_ALL: capture and input need most desktop rights, and SYSTEM has them all.</summary>
    private const uint GenericAll = 0x10000000;

    /// <summary>Desktop names are short ("Default", "Winlogon"); longer ones are cut, which is fine for comparing.</summary>
    private const int NameBufferChars = 64;

    // Per thread: the handle of the desktop this class moved the thread to, kept open while the
    // thread is on it, and that desktop's name.
    [ThreadStatic]
    private static CloseDesktopSafeHandle? _attached;

    [ThreadStatic]
    private static string? _attachedName;

    /// <summary>
    /// Puts the calling thread on the current input desktop if it is not there already.
    /// Returns that desktop's name (e.g. <c>Default</c> or <c>Winlogon</c>), or null when the
    /// input desktop cannot be opened or entered.
    /// </summary>
    public static unsafe string? AttachCurrentThread()
    {
        var raw = PInvoke.OpenInputDesktop(0, false, (DESKTOP_ACCESS_FLAGS)GenericAll);
        if (raw.IsNull)
        {
            return null;
        }

        var desktop = new CloseDesktopSafeHandle((nint)raw.Value, ownsHandle: true);
        var name = NameOf(raw);
        if (name is not null && string.Equals(name, _attachedName, StringComparison.OrdinalIgnoreCase))
        {
            desktop.Dispose();
            return name;
        }

        if (!PInvoke.SetThreadDesktop(raw))
        {
            desktop.Dispose();
            return null;
        }

        // The previous desktop is no longer in use by this thread, so its handle can close.
        _attached?.Dispose();
        _attached = desktop;
        _attachedName = name;
        return name;
    }

    private static unsafe string? NameOf(HDESK desktop)
    {
        var buffer = stackalloc char[NameBufferChars];
        uint neededBytes;
        if (!PInvoke.GetUserObjectInformation(
                new HANDLE(desktop.Value), USER_OBJECT_INFORMATION_INDEX.UOI_NAME, buffer, (uint)(NameBufferChars * sizeof(char)), &neededBytes))
        {
            return null;
        }

        return new string(buffer);
    }
}
