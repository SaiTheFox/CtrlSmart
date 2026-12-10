using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Desktop.Streaming;

/// <summary>
/// Counts what the streamer did and logs it every <see cref="LogInterval"/>: enough to tell
/// "the screen never changed" from "frames were captured but nothing was sent" in a field log,
/// and the figures ADR-0006 asks to be checked on real hardware.
/// </summary>
internal sealed partial class StreamStatistics(ILogger logger)
{
    private static readonly TimeSpan LogInterval = TimeSpan.FromSeconds(10);

    private TimeSpan _windowStart;
    private int _images;
    private int _frames;
    private int _keyframes;
    private long _bytes;

    public void ImageCaptured() => _images++;

    public void FrameSent(long bytes, bool keyframe)
    {
        _frames++;
        _bytes += bytes;
        if (keyframe)
        {
            _keyframes++;
        }
    }

    /// <summary>Logs and resets the counters once the interval has passed.</summary>
    public void LogIfDue(TimeSpan now)
    {
        var elapsed = now - _windowStart;
        if (elapsed < LogInterval)
        {
            return;
        }

        LogWindow(logger, elapsed.TotalSeconds, _images, _frames / elapsed.TotalSeconds, _bytes * 8 / elapsed.TotalSeconds / 1000, _keyframes);
        _windowStart = now;
        _images = _frames = _keyframes = 0;
        _bytes = 0;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Last {Seconds:F0} s: {Images} changed images, {FramesPerSecond:F1} fps sent, {Kbps:F0} kbit/s, {Keyframes} forced keyframes")]
    private static partial void LogWindow(ILogger logger, double seconds, int images, double framesPerSecond, double kbps, int keyframes);
}
