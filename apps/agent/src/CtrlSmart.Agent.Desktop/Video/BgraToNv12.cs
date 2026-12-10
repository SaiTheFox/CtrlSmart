namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>
/// CPU colour conversion and scaling, BGRA → NV12 (BT.601, limited range: what browsers
/// assume for H.264 without colour metadata). Only used when the GPU has no video processor
/// (ADR-0006); nearest-neighbour scaling keeps it cheap.
/// </summary>
internal static class BgraToNv12
{
    private const int BytesPerPixel = 4;

    /// <summary>Converts a whole BGRA image into an NV12 frame of the output size.</summary>
    /// <param name="bgra">Source pixels, <paramref name="stride"/> bytes per row.</param>
    /// <param name="stride">Bytes per source row (may include padding).</param>
    /// <param name="sourceWidth">Source width in pixels.</param>
    /// <param name="sourceHeight">Source height in pixels.</param>
    /// <param name="nv12">Destination, exactly <see cref="OutputSize.Nv12Bytes"/> bytes.</param>
    /// <param name="outputWidth">Output width (even).</param>
    /// <param name="outputHeight">Output height (even).</param>
    public static void Convert(
        ReadOnlySpan<byte> bgra,
        int stride,
        int sourceWidth,
        int sourceHeight,
        Span<byte> nv12,
        int outputWidth,
        int outputHeight)
    {
        var lumaBytes = outputWidth * outputHeight;
        var luma = nv12[..lumaBytes];
        var chroma = nv12[lumaBytes..];
        for (var y = 0; y < outputHeight; y++)
        {
            var sourceRow = bgra.Slice((int)((long)y * sourceHeight / outputHeight) * stride);
            var lumaRow = luma.Slice(y * outputWidth, outputWidth);
            var chromaRow = (y & 1) == 0 ? chroma.Slice(y / 2 * outputWidth, outputWidth) : Span<byte>.Empty;
            for (var x = 0; x < outputWidth; x++)
            {
                var pixel = sourceRow.Slice((int)((long)x * sourceWidth / outputWidth) * BytesPerPixel, BytesPerPixel);
                int b = pixel[0], g = pixel[1], r = pixel[2];
                lumaRow[x] = (byte)((((66 * r) + (129 * g) + (25 * b) + 128) >> 8) + 16);
                if (!chromaRow.IsEmpty && (x & 1) == 0)
                {
                    chromaRow[x] = (byte)((((-38 * r) - (74 * g) + (112 * b) + 128) >> 8) + 128);
                    chromaRow[x + 1] = (byte)((((112 * r) - (94 * g) - (18 * b) + 128) >> 8) + 128);
                }
            }
        }
    }
}
