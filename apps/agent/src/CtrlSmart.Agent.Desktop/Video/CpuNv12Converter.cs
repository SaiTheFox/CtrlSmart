using CtrlSmart.Agent.Protocol.Messages;
using Vortice.Direct3D11;

namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>
/// Fallback for adapters without a usable video processor (ADR-0006): copies the image to a
/// CPU-readable texture and converts it with <see cref="BgraToNv12"/>.
/// </summary>
internal sealed class CpuNv12Converter(ID3D11Device device, ID3D11DeviceContext context, DisplaySize output) : IFrameConverter
{
    private ID3D11Texture2D? _staging;

    /// <inheritdoc />
    public void Update(ID3D11Texture2D desktopImage)
    {
        ArgumentNullException.ThrowIfNull(desktopImage);
        var description = desktopImage.Description;
        if (_staging is null || _staging.Description.Width != description.Width || _staging.Description.Height != description.Height)
        {
            _staging?.Dispose();
            _staging = device.CreateTexture2D(description with
            {
                MipLevels = 1,
                ArraySize = 1,
                Usage = ResourceUsage.Staging,
                BindFlags = BindFlags.None,
                CPUAccessFlags = CpuAccessFlags.Read,
                MiscFlags = ResourceOptionFlags.None,
            });
        }

        context.CopyResource(_staging, desktopImage);
    }

    /// <inheritdoc />
    public unsafe void ReadNv12(Span<byte> destination)
    {
        if (_staging is null)
        {
            throw new InvalidOperationException("No image has been captured yet.");
        }

        var width = (int)_staging.Description.Width;
        var height = (int)_staging.Description.Height;
        var mapped = context.Map(_staging, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
        try
        {
            var bgra = new ReadOnlySpan<byte>((void*)mapped.DataPointer, (int)mapped.RowPitch * height);
            BgraToNv12.Convert(bgra, (int)mapped.RowPitch, width, height, destination, output.Width, output.Height);
        }
        finally
        {
            context.Unmap(_staging, 0);
        }
    }

    /// <inheritdoc />
    public void Dispose() => _staging?.Dispose();
}
