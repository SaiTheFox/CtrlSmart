namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>
/// Caps the encoded frame rate (ADR-0006: at most 30 fps, and nothing while the screen is
/// still). The newest image is never lost: a frame that arrives early waits until it is due.
/// </summary>
/// <param name="maxFramesPerSecond">The cap.</param>
internal sealed class FramePacer(int maxFramesPerSecond)
{
    private readonly TimeSpan _interval = TimeSpan.FromSeconds(1.0 / maxFramesPerSecond);
    private TimeSpan? _lastSent;

    /// <summary>How long until a frame may be sent; zero when one may be sent now.</summary>
    public TimeSpan TimeUntilDue(TimeSpan now) =>
        _lastSent is { } last && now - last < _interval ? _interval - (now - last) : TimeSpan.Zero;

    /// <summary>Records that a frame was sent at <paramref name="now"/>.</summary>
    public void MarkSent(TimeSpan now) => _lastSent = now;
}
