using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace CtrlSmart.Agent.Windows.Display;

/// <summary>
/// Turns on displays that went to sleep (ADR-0006): a sleeping display produces no Desktop
/// Duplication frames, so a viewer of an idle machine would see nothing. Keeping the display on
/// (<c>SetThreadExecutionState</c>) does not turn it back on; user input does, so this sends one
/// mouse move of zero distance: the pointer does not move and nothing is clicked.
/// </summary>
public static class DisplayWake
{
    /// <summary>Wakes the displays of the desktop this thread is on.</summary>
    /// <exception cref="Win32Exception">The input was not accepted (e.g. a secure desktop is showing).</exception>
    public static unsafe void Wake()
    {
        var input = new INPUT
        {
            type = INPUT_TYPE.INPUT_MOUSE,
            Anonymous = { mi = new MOUSEINPUT { dwFlags = MOUSE_EVENT_FLAGS.MOUSEEVENTF_MOVE } },
        };
        if (PInvoke.SendInput(new ReadOnlySpan<INPUT>(&input, 1), sizeof(INPUT)) != 1)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "SendInput failed.");
        }
    }
}
