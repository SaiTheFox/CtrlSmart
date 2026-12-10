using CtrlSmart.Agent.Protocol.Messages;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>
/// Colour conversion and downscaling on the GPU with the D3D11 video processor (ADR-0006): a
/// 4K BGRA image becomes a 1080p NV12 frame without the CPU touching the pixels.
/// </summary>
internal sealed class GpuNv12Converter : IFrameConverter
{
    private static readonly Rational FrameRate = new(30, 1);

    private readonly ID3D11DeviceContext _context;
    private readonly ID3D11VideoDevice _videoDevice;
    private readonly ID3D11VideoContext _videoContext;
    private readonly DisplaySize _output;
    private readonly ID3D11Texture2D _nv12;
    private readonly ID3D11Texture2D _readback;
    private ProcessorForInput? _processor;

    /// <summary>Creates the converter for images of <paramref name="sourceWidth"/>×<paramref name="sourceHeight"/>.</summary>
    /// <exception cref="NotSupportedException">The device has no video processor that outputs NV12.</exception>
    public GpuNv12Converter(ID3D11Device device, ID3D11DeviceContext context, int sourceWidth, int sourceHeight, DisplaySize output)
    {
        ArgumentNullException.ThrowIfNull(device);
        _context = context;
        _output = output;
        _videoDevice = device.QueryInterfaceOrNull<ID3D11VideoDevice>()
            ?? throw new NotSupportedException("The display adapter has no D3D11 video device.");
        _videoContext = context.QueryInterface<ID3D11VideoContext>();
        _nv12 = device.CreateTexture2D(Nv12Texture(ResourceUsage.Default, BindFlags.RenderTarget, CpuAccessFlags.None));
        _readback = device.CreateTexture2D(Nv12Texture(ResourceUsage.Staging, BindFlags.None, CpuAccessFlags.Read));
        _processor = ProcessorForInput.Create(device, _videoDevice, _nv12, sourceWidth, sourceHeight, output, FrameRate);
    }

    /// <inheritdoc />
    public void Update(ID3D11Texture2D desktopImage)
    {
        ArgumentNullException.ThrowIfNull(desktopImage);
        var description = desktopImage.Description;
        if (_processor is null || !_processor.Accepts(description))
        {
            // The display mode changed: rebuild for the new input size, same output.
            _processor?.Dispose();
            _processor = null;
            _processor = ProcessorForInput.Create(
                _context.Device, _videoDevice, _nv12, (int)description.Width, (int)description.Height, _output, FrameRate);
        }

        _context.CopyResource(_processor.Input, desktopImage);
        _processor.Blt(_videoContext);
    }

    /// <inheritdoc />
    public unsafe void ReadNv12(Span<byte> destination)
    {
        _context.CopyResource(_readback, _nv12);
        var mapped = _context.Map(_readback, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
        try
        {
            var width = _output.Width;
            var height = _output.Height;
            var source = new ReadOnlySpan<byte>((void*)mapped.DataPointer, (int)mapped.RowPitch * height * 3 / 2);
            // In a mapped NV12 texture the chroma plane starts right after Height luma rows.
            for (var row = 0; row < height * 3 / 2; row++)
            {
                source.Slice(row * (int)mapped.RowPitch, width).CopyTo(destination.Slice(row * width, width));
            }
        }
        finally
        {
            _context.Unmap(_readback, 0);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _processor?.Dispose();
        _readback.Dispose();
        _nv12.Dispose();
        _videoContext.Dispose();
        _videoDevice.Dispose();
    }

    private Texture2DDescription Nv12Texture(ResourceUsage usage, BindFlags bindFlags, CpuAccessFlags cpuAccess) => new()
    {
        Width = (uint)_output.Width,
        Height = (uint)_output.Height,
        MipLevels = 1,
        ArraySize = 1,
        Format = Format.NV12,
        SampleDescription = new SampleDescription(1, 0),
        Usage = usage,
        BindFlags = bindFlags,
        CPUAccessFlags = cpuAccess,
    };
}
