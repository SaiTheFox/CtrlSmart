namespace PixelPipeline;

// SPIKE: CPU BGRA -> NV12 (BT.601 limited range), integer math. Measured to decide whether
// the conversion needs to move to the GPU (D3D11 video processor) in the real helper.
static class BgraToNv12
{
    public static unsafe void Convert(IntPtr bgra, int stride, int width, int height, byte* nv12)
    {
        byte* src = (byte*)bgra;
        byte* yPlane = nv12;
        byte* uvPlane = nv12 + (width * height);
        for (int y = 0; y < height; y++)
        {
            byte* row = src + ((long)y * stride);
            byte* yRow = yPlane + ((long)y * width);
            for (int x = 0; x < width; x++)
            {
                int b = row[x * 4], g = row[(x * 4) + 1], r = row[(x * 4) + 2];
                yRow[x] = (byte)(((66 * r + 129 * g + 25 * b + 128) >> 8) + 16);
            }
            if ((y & 1) == 0)
            {
                byte* uvRow = uvPlane + ((long)(y / 2) * width);
                for (int x = 0; x < width; x += 2)
                {
                    int b = row[x * 4], g = row[(x * 4) + 1], r = row[(x * 4) + 2];
                    uvRow[x] = (byte)(((-38 * r - 74 * g + 112 * b + 128) >> 8) + 128);
                    uvRow[x + 1] = (byte)(((112 * r - 94 * g - 18 * b + 128) >> 8) + 128);
                }
            }
        }
    }
}
