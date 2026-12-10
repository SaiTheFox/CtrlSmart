using Vortice.Direct3D11;

namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>
/// Turns desktop images (BGRA textures) into NV12 frames at the output size. Split in two so
/// every changed image costs only GPU work, and the read back to memory happens only for the
/// frames that are actually encoded (ADR-0006: ≤ 30 fps, whatever the display refresh rate).
/// </summary>
internal interface IFrameConverter : IDisposable
{
    /// <summary>Takes the newest desktop image. The texture is only valid during this call.</summary>
    void Update(ID3D11Texture2D desktopImage);

    /// <summary>Writes the newest image as NV12 into <paramref name="destination"/>.</summary>
    void ReadNv12(Span<byte> destination);
}
