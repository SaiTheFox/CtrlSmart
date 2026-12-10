namespace PixelPipeline;

// SPIKE: generated BGRA frames for when no live display is available (display asleep).
// "ui": static desktop-like background with a moving 800x500 window (typical remote-support load).
// "full": every pixel changes every frame (worst case, e.g. video playback).
sealed class SyntheticSource(int width, int height, string mode)
{
    readonly byte[] _frame = new byte[width * height * 4];
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    int _n;

    public int Width => width;
    public int Height => height;

    public unsafe bool TryCapture(uint timeoutMs, Action<IntPtr, int> onFrame)
    {
        // Pace like DXGI at a 60 Hz desktop.
        var due = TimeSpan.FromSeconds(_n / 60.0);
        var wait = due - _clock.Elapsed;
        if (wait > TimeSpan.Zero) Thread.Sleep(wait);
        _n++;
        int t = _n;
        fixed (byte* p = _frame)
        {
            if (mode == "full" || t == 1)
            {
                for (int y = 0; y < height; y++)
                {
                    byte* row = p + (long)y * width * 4;
                    for (int x = 0; x < width; x++)
                    {
                        row[x * 4] = (byte)(x + t * 3); row[x * 4 + 1] = (byte)(y + t * 2); row[x * 4 + 2] = (byte)((x ^ y) + t); row[x * 4 + 3] = 255;
                    }
                }
            }
            if (mode == "ui")
            {
                int bx = (int)((Math.Sin(t / 40.0) + 1) / 2 * (width - 800)), by = (int)((Math.Cos(t / 55.0) + 1) / 2 * (height - 500));
                for (int y = by; y < by + 500; y++)
                {
                    byte* row = p + (long)y * width * 4;
                    for (int x = bx; x < bx + 800; x++)
                    {
                        bool text = ((x / 7 + y / 14 + t) % 5) == 0 && (y % 14) < 10;
                        row[x * 4] = text ? (byte)30 : (byte)240; row[x * 4 + 1] = text ? (byte)30 : (byte)240; row[x * 4 + 2] = text ? (byte)30 : (byte)240;
                    }
                }
            }
            onFrame((IntPtr)p, width * 4);
        }
        return true;
    }
}
