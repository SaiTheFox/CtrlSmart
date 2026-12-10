using Vortice.Direct3D11;

namespace CtrlSmart.Agent.Desktop.Capture;

/// <summary>
/// One new desktop image, valid only until disposed: Desktop Duplication hands out one frame at
/// a time, and the next cannot be acquired until this one is released.
/// </summary>
internal sealed class DesktopFrame(ID3D11Texture2D texture, Action release) : IDisposable
{
    /// <summary>The image, a BGRA texture on the capture device.</summary>
    public ID3D11Texture2D Texture { get; } = texture;

    /// <inheritdoc />
    public void Dispose()
    {
        Texture.Dispose();
        release();
    }
}
