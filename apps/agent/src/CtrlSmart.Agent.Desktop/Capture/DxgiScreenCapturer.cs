using CtrlSmart.Agent.Windows.Desktops;
using Microsoft.Extensions.Logging;
using SharpGen.Runtime;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace CtrlSmart.Agent.Desktop.Capture;

/// <summary>
/// Captures the primary display with DXGI Desktop Duplication (brief §8.6). Only frames whose
/// image changed are returned, so a still screen costs nothing. When Windows takes the
/// duplication away (display mode change, desktop switch, displays waking up) it is re-created
/// on the next call.
/// </summary>
internal sealed partial class DxgiScreenCapturer : IDisposable
{
    /// <summary>INVALID_CALL retries allowed without a working call in between, so a lasting fault fails instead of spinning.</summary>
    private const int MaxInvalidCallResets = 3;

    private readonly ILogger _logger;
    private readonly IDXGIOutput1 _output;
    private IDXGIOutputDuplication? _duplication;
    private bool _needsFirstImage = true;
    private int _invalidCallResets;
    private string? _desktop;

    private DxgiScreenCapturer(ID3D11Device device, ID3D11DeviceContext context, IDXGIOutput1 output, ILogger logger)
    {
        Device = device;
        Context = context;
        _output = output;
        _logger = logger;
    }

    /// <summary>The D3D11 device frames live on; converters must use the same one.</summary>
    public ID3D11Device Device { get; }

    /// <summary>The immediate context of <see cref="Device"/>.</summary>
    public ID3D11DeviceContext Context { get; }

    /// <summary>The display's size in pixels when it was opened; frames carry their own size if it changes later.</summary>
    public (int Width, int Height) SourceSize { get; private set; }

    /// <summary>Opens the primary display: the output whose desktop origin is (0,0).</summary>
    /// <exception cref="ScreenCaptureException">No primary output, or duplication is unavailable.</exception>
    public static DxgiScreenCapturer OpenPrimaryDisplay(ILogger logger)
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint adapterIndex = 0; factory.EnumAdapters1(adapterIndex, out var adapter).Success; adapterIndex++)
        {
            using (adapter)
            {
                for (uint outputIndex = 0; adapter.EnumOutputs(outputIndex, out var output).Success; outputIndex++)
                {
                    using (output)
                    {
                        var bounds = output.Description.DesktopCoordinates;
                        if (output.Description.AttachedToDesktop && bounds.Left == 0 && bounds.Top == 0)
                        {
                            return Open(adapter, output, logger);
                        }
                    }
                }
            }
        }

        throw new ScreenCaptureException("No display is attached to the desktop.");
    }

    /// <summary>
    /// Waits up to <paramref name="timeout"/> for a changed desktop image. Null when nothing
    /// changed, or while duplication is unavailable (e.g. the secure desktop is showing).
    /// </summary>
    public DesktopFrame? TryAcquireFrame(TimeSpan timeout)
    {
        var duplication = _duplication ??= TryDuplicate();
        if (duplication is null)
        {
            // Not available right now; wait out the interval instead of spinning.
            Thread.Sleep(timeout);
            return null;
        }

        var result = duplication.AcquireNextFrame((uint)timeout.TotalMilliseconds, out var info, out var resource);
        if (result == Vortice.DXGI.ResultCode.WaitTimeout)
        {
            _invalidCallResets = 0;
            return null;
        }

        // ACCESS_LOST is the documented signal. INVALID_CALL comes instead when sleeping monitors
        // wake and the displays are enumerated again, which the first remote click of a session
        // can cause. Both leave this duplication unusable; a new one works.
        if (result == Vortice.DXGI.ResultCode.AccessLost
            || (result == Vortice.DXGI.ResultCode.InvalidCall && ++_invalidCallResets <= MaxInvalidCallResets))
        {
            LogDuplicationLost(_logger, result.Code);
            ResetDuplication();
            return null;
        }

        result.CheckError();
        _invalidCallResets = 0;
        // LastPresentTime 0 means only the pointer moved: the image is the same as before.
        if (info.LastPresentTime == 0 && !_needsFirstImage)
        {
            resource.Dispose();
            duplication.ReleaseFrame();
            return null;
        }

        _needsFirstImage = false;
        using (resource)
        {
            return new DesktopFrame(resource.QueryInterface<ID3D11Texture2D>(), () => duplication.ReleaseFrame());
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _duplication?.Dispose();
        _output.Dispose();
        Context.Dispose();
        Device.Dispose();
    }

    private static DxgiScreenCapturer Open(IDXGIAdapter1 adapter, IDXGIOutput output, ILogger logger)
    {
        var result = D3D11.D3D11CreateDevice(
            adapter,
            DriverType.Unknown,
            // VideoSupport: the GPU converter needs the video processor on this device.
            DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport,
            [FeatureLevel.Level_11_0],
            out ID3D11Device? device,
            out ID3D11DeviceContext? context);
        if (result.Failure)
        {
            // Some adapters (basic display drivers in VMs) have no video support; capture still works.
            D3D11.D3D11CreateDevice(
                adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport, [FeatureLevel.Level_11_0], out device, out context)
                .CheckError();
        }

        var capturer = new DxgiScreenCapturer(device!, context!, output.QueryInterface<IDXGIOutput1>(), logger);
        capturer._duplication = capturer.TryDuplicate();
        if (capturer._duplication is null)
        {
            capturer.Dispose();
            throw new ScreenCaptureException("Desktop Duplication is not available for the primary display.");
        }

        var mode = capturer._duplication.Description.ModeDescription;
        capturer.SourceSize = ((int)mode.Width, (int)mode.Height);
        LogOpened(logger, output.Description.DeviceName, adapter.Description1.Description);
        return capturer;
    }

    private IDXGIOutputDuplication? TryDuplicate()
    {
        // Duplication shows the desktop of the calling thread, so move to the one with input: the
        // secure desktop (Ctrl+Alt+Del, UAC, lock screen) while it shows, when running as SYSTEM.
        // A desktop switch is what made the previous duplication fail, so this follows each one.
        var desktop = InputDesktop.AttachCurrentThread();
        if (!string.Equals(desktop, _desktop, StringComparison.OrdinalIgnoreCase))
        {
            _desktop = desktop;
            LogDesktop(_logger, desktop ?? "(input desktop not accessible)");
        }

        try
        {
            var duplication = _output.DuplicateOutput(Device);
            _needsFirstImage = true;
            return duplication;
        }
        catch (SharpGenException exception)
        {
            // E_ACCESSDENIED on the secure desktop when not SYSTEM (development); it comes back afterwards.
            LogDuplicateFailed(_logger, exception.ResultCode.Code);
            return null;
        }
    }

    private void ResetDuplication()
    {
        _duplication?.Dispose();
        _duplication = null;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Capturing the {Desktop} desktop")]
    private static partial void LogDesktop(ILogger logger, string desktop);

    [LoggerMessage(Level = LogLevel.Information, Message = "Capturing {Output} on {Adapter}")]
    private static partial void LogOpened(ILogger logger, string output, string adapter);

    [LoggerMessage(Level = LogLevel.Information, Message = "Desktop Duplication was lost (0x{Code:X8}: mode change, desktop switch or displays waking); re-creating it")]
    private static partial void LogDuplicationLost(ILogger logger, int code);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Desktop Duplication is unavailable right now (0x{Code:X8})")]
    private static partial void LogDuplicateFailed(ILogger logger, int code);
}
