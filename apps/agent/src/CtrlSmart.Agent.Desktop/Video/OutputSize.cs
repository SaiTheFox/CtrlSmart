using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>The size the video is encoded at (ADR-0006): the screen, scaled down to fit 1920×1080.</summary>
internal static class OutputSize
{
    /// <summary>Largest encoded width; 1080p is the quality target in brief §8.6.</summary>
    public const int MaxWidth = 1920;

    /// <summary>Largest encoded height.</summary>
    public const int MaxHeight = 1080;

    /// <summary>
    /// Fits <paramref name="sourceWidth"/>×<paramref name="sourceHeight"/> inside the maximum,
    /// keeping the aspect ratio and never scaling up. Both sides are even, as NV12 requires.
    /// </summary>
    public static DisplaySize Fit(int sourceWidth, int sourceHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceWidth, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceHeight, 2);
        var scale = Math.Min(1.0, Math.Min((double)MaxWidth / sourceWidth, (double)MaxHeight / sourceHeight));
        return new DisplaySize(Even(sourceWidth * scale), Even(sourceHeight * scale));
    }

    /// <summary>Bytes in one NV12 frame: a full-size luma plane and a half-size interleaved chroma plane.</summary>
    public static int Nv12Bytes(DisplaySize size)
    {
        ArgumentNullException.ThrowIfNull(size);
        return size.Width * size.Height * 3 / 2;
    }

    private static int Even(double value) => Math.Max(2, (int)value & ~1);
}
