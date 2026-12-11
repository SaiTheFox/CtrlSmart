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
}

/// <summary>The real injector: <see cref="NativeInput"/> (<c>SendInput</c>).</summary>
internal sealed class WindowsInputInjector : IInputInjector
{
    /// <inheritdoc />
    public void MoveTo(double x, double y) => NativeInput.MoveTo(x, y);

    /// <inheritdoc />
    public void Button(PointerButton button, bool pressed) => NativeInput.Button(button, pressed);

    /// <inheritdoc />
    public void Wheel(int right, int down) => NativeInput.Wheel(right, down);

    /// <inheritdoc />
    public void Key(KeyScanCode key, bool pressed) => NativeInput.Key(key, pressed);
}
