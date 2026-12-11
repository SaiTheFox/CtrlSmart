using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace CtrlSmart.Agent.Windows.Input;

/// <summary>A mouse button <see cref="NativeInput"/> can press.</summary>
public enum PointerButton
{
    /// <summary>The primary button.</summary>
    Left,

    /// <summary>The wheel button.</summary>
    Middle,

    /// <summary>The secondary button.</summary>
    Right,

    /// <summary>The first side button (XBUTTON1).</summary>
    Back,

    /// <summary>The second side button (XBUTTON2).</summary>
    Forward,
}

/// <summary>
/// Injects mouse and keyboard input into the desktop this thread is on, through <c>SendInput</c>
/// (ADR-0009). Every method throws <see cref="Win32Exception"/> when Windows refuses the input,
/// for example while a secure desktop (UAC, the lock screen) is showing.
/// </summary>
public static class NativeInput
{
    /// <summary>Absolute mouse coordinates span 0–65535 across the primary monitor.</summary>
    private const double AbsoluteRange = 65535;

    /// <summary><c>mouseData</c> values that pick the side button for XDOWN/XUP.</summary>
    private const int XButton1 = 0x0001;
    private const int XButton2 = 0x0002;

    /// <summary>Moves the pointer to a fraction (0–1) of the primary monitor's width and height.</summary>
    public static void MoveTo(double x, double y) =>
        SendMouse(
            MOUSE_EVENT_FLAGS.MOUSEEVENTF_MOVE | MOUSE_EVENT_FLAGS.MOUSEEVENTF_ABSOLUTE,
            data: 0,
            (int)Math.Round(Math.Clamp(x, 0, 1) * AbsoluteRange),
            (int)Math.Round(Math.Clamp(y, 0, 1) * AbsoluteRange));

    /// <summary>Presses or releases <paramref name="button"/> where the pointer is.</summary>
    public static void Button(PointerButton button, bool pressed)
    {
        var (flags, data) = button switch
        {
            PointerButton.Left => (pressed ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTDOWN : MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTUP, 0),
            PointerButton.Middle => (pressed ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_MIDDLEDOWN : MOUSE_EVENT_FLAGS.MOUSEEVENTF_MIDDLEUP, 0),
            PointerButton.Right => (pressed ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTDOWN : MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTUP, 0),
            PointerButton.Back => (pressed ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_XDOWN : MOUSE_EVENT_FLAGS.MOUSEEVENTF_XUP, XButton1),
            PointerButton.Forward => (pressed ? MOUSE_EVENT_FLAGS.MOUSEEVENTF_XDOWN : MOUSE_EVENT_FLAGS.MOUSEEVENTF_XUP, XButton2),
            _ => throw new ArgumentOutOfRangeException(nameof(button), button, "Unknown button."),
        };
        SendMouse(flags, data, dx: 0, dy: 0);
    }

    /// <summary>
    /// Scrolls by wheel units (120 per notch). <paramref name="down"/> and <paramref name="right"/>
    /// are positive downwards and rightwards; Windows counts the vertical wheel the other way.
    /// </summary>
    public static void Wheel(int right, int down)
    {
        if (down != 0)
        {
            SendMouse(MOUSE_EVENT_FLAGS.MOUSEEVENTF_WHEEL, -down, dx: 0, dy: 0);
        }

        if (right != 0)
        {
            SendMouse(MOUSE_EVENT_FLAGS.MOUSEEVENTF_HWHEEL, right, dx: 0, dy: 0);
        }
    }

    /// <summary>Presses or releases the physical key <paramref name="key"/>.</summary>
    public static unsafe void Key(KeyScanCode key, bool pressed)
    {
        var flags = KEYBD_EVENT_FLAGS.KEYEVENTF_SCANCODE;
        if (key.Extended)
        {
            flags |= KEYBD_EVENT_FLAGS.KEYEVENTF_EXTENDEDKEY;
        }

        if (!pressed)
        {
            flags |= KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP;
        }

        var input = new INPUT
        {
            type = INPUT_TYPE.INPUT_KEYBOARD,
            Anonymous = { ki = new KEYBDINPUT { wScan = key.Code, dwFlags = flags } },
        };
        Send(&input);
    }

    private static unsafe void SendMouse(MOUSE_EVENT_FLAGS flags, int data, int dx, int dy)
    {
        var input = new INPUT
        {
            type = INPUT_TYPE.INPUT_MOUSE,
            Anonymous = { mi = new MOUSEINPUT { dx = dx, dy = dy, mouseData = unchecked((uint)data), dwFlags = flags } },
        };
        Send(&input);
    }

    private static unsafe void Send(INPUT* input)
    {
        if (PInvoke.SendInput(new ReadOnlySpan<INPUT>(input, 1), sizeof(INPUT)) != 1)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "SendInput was refused.");
        }
    }
}
