using CtrlSmart.Agent.Windows.Desktops;
using CtrlSmart.Agent.Windows.Input;

namespace CtrlSmart.Agent.Desktop.Input;

/// <summary>
/// Puts input on the endpoint's desktop. Behind an interface so <see cref="RemoteInput"/> can be
/// tested without moving the real pointer. Every method throws
/// <see cref="System.ComponentModel.Win32Exception"/> when Windows refuses the input.
/// </summary>
internal interface IInputInjector
{
    /// <summary>Moves the pointer to a fraction (0–1) of the shared screen.</summary>
    void MoveTo(double x, double y);

    /// <summary>Presses or releases a mouse button where the pointer is.</summary>
    void Button(PointerButton button, bool pressed);

    /// <summary>Scrolls by wheel units (120 per notch), positive rightwards and downwards.</summary>
    void Wheel(int right, int down);

    /// <summary>Presses or releases a physical key.</summary>
    void Key(KeyScanCode key, bool pressed);

    /// <summary>Types text as characters; <c>\n</c> presses Enter and <c>\t</c> presses Tab.</summary>
    void Text(string text);
}

/// <summary>
/// The real injector: <see cref="NativeInput"/> and <see cref="NativeText"/> (<c>SendInput</c>),
/// run on a thread that follows the input desktop so input reaches the Ctrl+Alt+Del screen, UAC
/// prompts and the lock screen when the helper runs as SYSTEM (ADR-0012).
/// </summary>
internal sealed class WindowsInputInjector(InputDesktopThread thread) : IInputInjector
{
    /// <inheritdoc />
    public void MoveTo(double x, double y) => thread.Invoke(() => NativeInput.MoveTo(x, y));

    /// <inheritdoc />
    public void Button(PointerButton button, bool pressed) => thread.Invoke(() => NativeInput.Button(button, pressed));

    /// <inheritdoc />
    public void Wheel(int right, int down) => thread.Invoke(() => NativeInput.Wheel(right, down));

    /// <inheritdoc />
    public void Key(KeyScanCode key, bool pressed) => thread.Invoke(() => NativeInput.Key(key, pressed));

    /// <inheritdoc />
    public void Text(string text) => thread.Invoke(() => NativeText.Type(text));
}
