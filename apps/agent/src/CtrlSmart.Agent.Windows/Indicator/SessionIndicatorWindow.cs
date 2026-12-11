using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Power;
using Windows.Win32.UI.WindowsAndMessaging;

namespace CtrlSmart.Agent.Windows.Indicator;

/// <summary>
/// The "someone is viewing this screen" notice (brief §8.3): a small top-most strip at the top
/// of the primary screen, excluded from screen capture so the viewer never sees it. Mouse input
/// passes through it to whatever is underneath: the technician cannot see it, so it must not
/// swallow their clicks, and the local user has nothing to click on it either. It runs on its
/// own thread with its own message loop. One per process.
/// </summary>
public sealed class SessionIndicatorWindow : ISessionIndicator
{
    private const string WindowClassName = "CtrlSmart.SessionIndicator";
    private const int WidthPixels = 460;
    private const int HeightPixels = 34;
    private const int TopMarginPixels = 8;

    /// <summary>Slightly see-through, so what lies under the strip stays visible to the local user.</summary>
    private const byte Opacity = 230;
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    /// <summary>Accent-coloured background (BGR order for COLORREF) and white text.</summary>
    private static readonly COLORREF Background = new(0x00FF8C4F);
    private static readonly COLORREF Foreground = new(0x00FFFFFF);

    // The window procedure is static and Win32 holds a pointer to this delegate, so both live as
    // long as the process. One indicator per process makes a static message safe.
    private static readonly WNDPROC WindowProcedure = HandleMessage;
    private static string _message = string.Empty;

    private readonly Thread _thread;
    private readonly TaskCompletionSource<HWND> _created = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private HWND _window;

    private SessionIndicatorWindow(string message)
    {
        _message = message;
        _thread = new Thread(RunMessageLoop) { IsBackground = true, Name = "Session indicator" };
    }

    /// <summary>Shows the indicator with <paramref name="message"/>.</summary>
    /// <exception cref="Win32Exception">The window could not be created.</exception>
    /// <exception cref="TimeoutException">The window thread did not start in time.</exception>
    public static async Task<SessionIndicatorWindow> ShowAsync(string message, CancellationToken cancellationToken)
    {
        var indicator = new SessionIndicatorWindow(message);
        indicator._thread.Start();
        indicator._window = await indicator._created.Task.WaitAsync(StartTimeout, cancellationToken).ConfigureAwait(false);
        return indicator;
    }

    /// <inheritdoc />
    public void SetMessage(string message)
    {
        Volatile.Write(ref _message, message);
        if (!_window.IsNull)
        {
            // Repainted on the window's own thread, which reads the new text.
            PInvoke.InvalidateRect(_window, (RECT?)null, bErase: true);
        }
    }

    /// <summary>Closes the window and ends its thread.</summary>
    public void Dispose()
    {
        if (!_window.IsNull)
        {
            PInvoke.PostMessage(_window, PInvoke.WM_CLOSE, default, default);
        }

        _thread.Join(StopTimeout);
    }

    private unsafe void RunMessageLoop()
    {
        // Execution state is per thread, and this thread lives exactly as long as the session:
        // keep the display on while someone is watching it.
        PInvoke.SetThreadExecutionState(
            EXECUTION_STATE.ES_CONTINUOUS | EXECUTION_STATE.ES_DISPLAY_REQUIRED | EXECUTION_STATE.ES_SYSTEM_REQUIRED);
        HWND window;
        try
        {
            window = CreateWindow();
        }
        catch (Win32Exception exception)
        {
            _created.SetException(exception);
            return;
        }

        _created.SetResult(window);
        while (PInvoke.GetMessage(out var message, HWND.Null, 0, 0) > 0)
        {
            PInvoke.TranslateMessage(message);
            PInvoke.DispatchMessage(message);
        }
    }

    private static unsafe HWND CreateWindow()
    {
        using var module = PInvoke.GetModuleHandle((string?)null);
        fixed (char* className = WindowClassName)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = WindowProcedure,
                hInstance = (HINSTANCE)module.DangerousGetHandle(),
                lpszClassName = className,
            };
            if (PInvoke.RegisterClassEx(windowClass) == 0)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "RegisterClassEx failed.");
            }
        }

        var workArea = PrimaryWorkArea();
        // Layered and transparent together make the window click-through: hit testing skips it,
        // so clicks (local ones and the technician's injected ones) reach the window beneath.
        var window = PInvoke.CreateWindowEx(
            WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
                | WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT,
            WindowClassName,
            "CtrlSmart",
            WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_VISIBLE,
            workArea.left + ((workArea.right - workArea.left - WidthPixels) / 2),
            workArea.top + TopMarginPixels,
            WidthPixels,
            HeightPixels,
            HWND.Null,
            null,
            module,
            null);
        if (window.IsNull)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "CreateWindowEx failed.");
        }

        // A layered window stays invisible until it has its attributes.
        if (!PInvoke.SetLayeredWindowAttributes(window, default, Opacity, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA))
        {
            var error = Marshal.GetLastPInvokeError();
            PInvoke.DestroyWindow(window);
            throw new Win32Exception(error, "SetLayeredWindowAttributes failed.");
        }

        // Keep the notice out of the captured image (Windows 10 2004 and later).
        PInvoke.SetWindowDisplayAffinity(window, WINDOW_DISPLAY_AFFINITY.WDA_EXCLUDEFROMCAPTURE);
        return window;
    }

    private static unsafe RECT PrimaryWorkArea()
    {
        RECT workArea;
        return PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETWORKAREA, 0, &workArea, 0)
            ? workArea
            : new RECT { left = 0, top = 0, right = WidthPixels, bottom = HeightPixels };
    }

    private static LRESULT HandleMessage(HWND window, uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case PInvoke.WM_PAINT:
                Paint(window);
                return default;
            case PInvoke.WM_CLOSE:
                PInvoke.DestroyWindow(window);
                return default;
            case PInvoke.WM_DESTROY:
                PInvoke.PostQuitMessage(0);
                return default;
            default:
                return PInvoke.DefWindowProc(window, message, wParam, lParam);
        }
    }

    private static unsafe void Paint(HWND window)
    {
        var context = PInvoke.BeginPaint(window, out var paint);
        try
        {
            using var brush = new DeleteObjectSafeHandle(PInvoke.CreateSolidBrush(Background), ownsHandle: true);
            PInvoke.FillRect(context, paint.rcPaint, brush);
            PInvoke.SetTextColor(context, Foreground);
            PInvoke.SetBkMode(context, BACKGROUND_MODE.TRANSPARENT);
            var bounds = new RECT { left = 0, top = 0, right = WidthPixels, bottom = HeightPixels };
            var message = Volatile.Read(ref _message);
            fixed (char* text = message)
            {
                PInvoke.DrawText(
                    context,
                    text,
                    message.Length,
                    ref bounds,
                    DRAW_TEXT_FORMAT.DT_CENTER | DRAW_TEXT_FORMAT.DT_VCENTER | DRAW_TEXT_FORMAT.DT_SINGLELINE | DRAW_TEXT_FORMAT.DT_END_ELLIPSIS);
            }
        }
        finally
        {
            PInvoke.EndPaint(window, paint);
        }
    }
}
