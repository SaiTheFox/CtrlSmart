using SharpGen.Runtime;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace PixelPipeline;

// SPIKE: DXGI Desktop Duplication of the primary output, copied to a CPU staging texture.
sealed class ScreenCapture : IDisposable
{
    readonly ID3D11Device _device;
    readonly ID3D11DeviceContext _context;
    readonly IDXGIOutputDuplication _duplication;
    readonly ID3D11Texture2D _staging;

    public static long Timeouts, PointerOnly, Images;
    bool _first = true;

    public int Width { get; }
    public int Height { get; }

    public ScreenCapture()
    {
        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint a = 0; factory.EnumAdapters1(a, out var adapter).Success; a++)
        {
            for (uint o = 0; adapter.EnumOutputs(o, out var output).Success; o++)
            {
                var desc = output.Description;
                if (desc.AttachedToDesktop && desc.DesktopCoordinates.Left == 0 && desc.DesktopCoordinates.Top == 0)
                {
                    D3D11.D3D11CreateDevice(adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport,
                        [FeatureLevel.Level_11_0], out ID3D11Device device, out ID3D11DeviceContext context).CheckError();
                    _device = device!;
                    _context = context!;
                    using var output1 = output.QueryInterface<IDXGIOutput1>();
                    _duplication = output1.DuplicateOutput(_device);
                    Width = (int)_duplication.Description.ModeDescription.Width;
                    Height = (int)_duplication.Description.ModeDescription.Height;
                    _staging = _device.CreateTexture2D(new Texture2DDescription
                    {
                        Width = (uint)Width, Height = (uint)Height, MipLevels = 1, ArraySize = 1,
                        Format = Format.B8G8R8A8_UNorm, SampleDescription = new SampleDescription(1, 0),
                        Usage = ResourceUsage.Staging, CPUAccessFlags = CpuAccessFlags.Read,
                    });
                    Console.WriteLine($"Capturing {desc.DeviceName} {Width}x{Height} on {adapter.Description1.Description}");
                    output.Dispose();
                    adapter.Dispose();
                    return;
                }
                output.Dispose();
            }
            adapter.Dispose();
        }
        throw new InvalidOperationException("No primary output found.");
    }

    /// Waits up to timeoutMs for a new desktop image. Calls onFrame with BGRA pixels while mapped.
    public unsafe bool TryCapture(uint timeoutMs, Action<IntPtr, int> onFrame)
    {
        Result result = _duplication.AcquireNextFrame(timeoutMs, out var info, out var resource);
        if (result == Vortice.DXGI.ResultCode.WaitTimeout)
        {
            Timeouts++;
            return false;
        }
        result.CheckError();
        try
        {
            if (info.LastPresentTime == 0 && !_first)
            {
                PointerOnly++;
                return false; // pointer-only update, image unchanged
            }
            _first = false;
            Images++;
            using var texture = resource.QueryInterface<ID3D11Texture2D>();
            _context.CopyResource(_staging, texture);
            var mapped = _context.Map(_staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
            try
            {
                onFrame(mapped.DataPointer, (int)mapped.RowPitch);
            }
            finally
            {
                _context.Unmap(_staging, 0);
            }
            return true;
        }
        finally
        {
            resource.Dispose();
            _duplication.ReleaseFrame();
        }
    }

    public void Dispose()
    {
        _staging.Dispose();
        _duplication.Dispose();
        _context.Dispose();
        _device.Dispose();
    }
}
