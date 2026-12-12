using CtrlSmart.Agent.Windows.Desktops;
using System.ComponentModel;
using System.Diagnostics;
using CtrlSmart.Agent.Desktop.Capture;
using CtrlSmart.Agent.Desktop.Transport;
using CtrlSmart.Agent.Desktop.Video;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Windows.Display;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Desktop.Streaming;

/// <summary>
/// The capture → convert → encode → send loop (ADR-0006), on its own thread because every step
/// is a blocking native call. Frames are encoded only when the image changed, at most
/// <see cref="MaxFramesPerSecond"/> times a second; a keyframe request re-encodes the last image
/// even when the screen is still, so a viewer that lost packets recovers at once.
/// </summary>
internal sealed partial class ScreenStreamer : IScreenStreamer
{
    /// <summary>The frame-rate cap (ADR-0006).</summary>
    public const int MaxFramesPerSecond = 30;

    /// <summary>How long one wait for a new image lasts when nothing is pending.</summary>
    private static readonly TimeSpan IdlePollInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Desktop Duplication returns the current image at once when the display is on; nothing by
    /// then means it is asleep, and it is woken (ADR-0006).
    /// </summary>
    private static readonly TimeSpan DisplayWakeDelay = TimeSpan.FromSeconds(1);

    private readonly DxgiScreenCapturer _capturer;
    private readonly IFrameConverter _converter;
    private readonly IVideoEncoder _encoder;
    private readonly ILogger _logger;
    private readonly byte[] _nv12;
    private int _keyframeRequested;

    private ScreenStreamer(DxgiScreenCapturer capturer, IFrameConverter converter, IVideoEncoder encoder, DisplaySize outputSize, ILogger logger)
    {
        _capturer = capturer;
        _converter = converter;
        _encoder = encoder;
        _logger = logger;
        OutputSize = outputSize;
        _nv12 = new byte[Video.OutputSize.Nv12Bytes(outputSize)];
    }

    /// <inheritdoc />
    public DisplaySize OutputSize { get; }

    /// <summary>Opens the primary display and builds the pipeline for it.</summary>
    /// <exception cref="ScreenCaptureException">The screen cannot be captured.</exception>
    /// <exception cref="NotSupportedException">No H.264 encoder is available.</exception>
    public static ScreenStreamer ForPrimaryDisplay(ILogger logger)
    {
        DxgiScreenCapturer capturer;
        using (var opener = new InputDesktopThread("Screen open"))
        {
            // On a thread of its own on the input desktop, so a session can start while the lock
            // screen or a UAC prompt shows, without moving the caller's thread to another desktop.
            capturer = opener.Invoke(() => DxgiScreenCapturer.OpenPrimaryDisplay(logger));
        }

        IFrameConverter? converter = null;
        try
        {
            var (sourceWidth, sourceHeight) = capturer.SourceSize;
            var outputSize = Video.OutputSize.Fit(sourceWidth, sourceHeight);
            converter = CreateConverter(capturer, sourceWidth, sourceHeight, outputSize, logger);
            var encoder = new MediaFoundationH264Encoder(outputSize, MaxFramesPerSecond);
            LogPipeline(logger, sourceWidth, sourceHeight, outputSize.Width, outputSize.Height, encoder.Name, encoder.CanForceKeyframes);
            return new ScreenStreamer(capturer, converter, encoder, outputSize, logger);
        }
        catch
        {
            converter?.Dispose();
            capturer.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public Task StartAsync(IMediaTransport transport, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transport);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        transport.KeyframeRequested += OnKeyframeRequested;
        var thread = new Thread(() =>
        {
            try
            {
                Run(transport, cancellationToken);
                completion.SetResult();
            }
            catch (Exception exception)
            {
                // The thread's only way to report: the session ends the stream with an error.
                completion.SetException(exception);
            }
            finally
            {
                transport.KeyframeRequested -= OnKeyframeRequested;
            }
        })
        {
            IsBackground = true,
            Name = "Screen streamer",
        };
        thread.Start();
        return completion.Task;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _encoder.Dispose();
        _converter.Dispose();
        _capturer.Dispose();
    }

    private void Run(IMediaTransport transport, CancellationToken cancellationToken)
    {
        var loop = new LoopState(new FramePacer(MaxFramesPerSecond), new StreamStatistics(_logger), Stopwatch.StartNew());
        while (!cancellationToken.IsCancellationRequested)
        {
            if (!loop.HasImage && !loop.WokeDisplay && loop.Clock.Elapsed >= DisplayWakeDelay)
            {
                WakeDisplay();
                loop.WokeDisplay = true;
            }

            CaptureNext(loop);
            SendIfDue(loop, transport);
            loop.Statistics.LogIfDue(loop.Clock.Elapsed);
        }
    }

    /// <summary>Waits for a changed image (only until the next frame is due, if one is waiting) and converts it.</summary>
    private void CaptureNext(LoopState loop)
    {
        var wait = loop.Pending ? loop.Pacer.TimeUntilDue(loop.Clock.Elapsed) : IdlePollInterval;
        using var frame = _capturer.TryAcquireFrame(wait);
        if (frame is not null)
        {
            _converter.Update(frame.Texture);
            loop.HasImage = loop.Pending = true;
            loop.Statistics.ImageCaptured();
        }
    }

    /// <summary>Encodes and sends the newest image when the pacer allows, or at once for a keyframe request.</summary>
    private void SendIfDue(LoopState loop, IMediaTransport transport)
    {
        var keyframe = loop.HasImage && Interlocked.Exchange(ref _keyframeRequested, 0) == 1;
        var now = loop.Clock.Elapsed;
        if (!keyframe && !(loop.Pending && loop.Pacer.TimeUntilDue(now) == TimeSpan.Zero))
        {
            return;
        }

        _converter.ReadNv12(_nv12);
        long bytes = 0;
        foreach (var accessUnit in _encoder.Encode(_nv12, now, keyframe))
        {
            transport.SendFrame(now, accessUnit);
            bytes += accessUnit.Length;
        }

        loop.Pacer.MarkSent(now);
        loop.Pending = false;
        loop.Statistics.FrameSent(bytes, keyframe);
    }

    private void OnKeyframeRequested() => Interlocked.Exchange(ref _keyframeRequested, 1);

    private void WakeDisplay()
    {
        try
        {
            DisplayWake.Wake();
            LogWokeDisplay(_logger, DisplayWakeDelay.TotalSeconds);
        }
        catch (Win32Exception exception)
        {
            // Not fatal: the stream starts whenever the display comes back on by itself.
            LogWakeFailed(_logger, exception.Message);
        }
    }

    private static IFrameConverter CreateConverter(
        DxgiScreenCapturer capturer, int sourceWidth, int sourceHeight, DisplaySize outputSize, ILogger logger)
    {
        try
        {
            return new GpuNv12Converter(capturer.Device, capturer.Context, sourceWidth, sourceHeight, outputSize);
        }
        catch (Exception exception) when (exception is NotSupportedException or SharpGen.Runtime.SharpGenException)
        {
            LogCpuFallback(logger, exception.Message);
            return new CpuNv12Converter(capturer.Device, capturer.Context, outputSize);
        }
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Streaming {SourceWidth}x{SourceHeight} as {OutputWidth}x{OutputHeight} with {Encoder} (forced keyframes: {CanForceKeyframes})")]
    private static partial void LogPipeline(
        ILogger logger, int sourceWidth, int sourceHeight, int outputWidth, int outputHeight, string encoder, bool canForceKeyframes);

    [LoggerMessage(Level = LogLevel.Information, Message = "No screen image within {Seconds} s; woke the display")]
    private static partial void LogWokeDisplay(ILogger logger, double seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not wake the display: {Reason}")]
    private static partial void LogWakeFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No GPU video processor ({Reason}); converting on the CPU")]
    private static partial void LogCpuFallback(ILogger logger, string reason);

    /// <summary>What the loop carries from one iteration to the next.</summary>
    private sealed class LoopState(FramePacer pacer, StreamStatistics statistics, Stopwatch clock)
    {
        public FramePacer Pacer { get; } = pacer;

        public StreamStatistics Statistics { get; } = statistics;

        public Stopwatch Clock { get; } = clock;

        /// <summary>At least one image has been captured, so there is something to (re-)encode.</summary>
        public bool HasImage { get; set; }

        /// <summary>A captured image has not been sent yet.</summary>
        public bool Pending { get; set; }

        public bool WokeDisplay { get; set; }
    }
}
