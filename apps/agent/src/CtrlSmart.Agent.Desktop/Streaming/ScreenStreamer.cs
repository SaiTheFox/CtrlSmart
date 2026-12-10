using System.Diagnostics;
using CtrlSmart.Agent.Desktop.Capture;
using CtrlSmart.Agent.Desktop.Transport;
using CtrlSmart.Agent.Desktop.Video;
using CtrlSmart.Agent.Protocol.Messages;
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
        var capturer = DxgiScreenCapturer.OpenPrimaryDisplay(logger);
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
        var pacer = new FramePacer(MaxFramesPerSecond);
        var clock = Stopwatch.StartNew();
        var hasImage = false;
        var pending = false;
        while (!cancellationToken.IsCancellationRequested)
        {
            var wait = pending ? pacer.TimeUntilDue(clock.Elapsed) : IdlePollInterval;
            using (var frame = _capturer.TryAcquireFrame(wait))
            {
                if (frame is not null)
                {
                    _converter.Update(frame.Texture);
                    hasImage = pending = true;
                }
            }

            var keyframe = hasImage && Interlocked.Exchange(ref _keyframeRequested, 0) == 1;
            var now = clock.Elapsed;
            if ((pending && pacer.TimeUntilDue(now) == TimeSpan.Zero) || keyframe)
            {
                _converter.ReadNv12(_nv12);
                foreach (var accessUnit in _encoder.Encode(_nv12, now, keyframe))
                {
                    transport.SendFrame(now, accessUnit);
                }

                pacer.MarkSent(now);
                pending = false;
            }
        }
    }

    private void OnKeyframeRequested() => Interlocked.Exchange(ref _keyframeRequested, 1);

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

    [LoggerMessage(Level = LogLevel.Warning, Message = "No GPU video processor ({Reason}); converting on the CPU")]
    private static partial void LogCpuFallback(ILogger logger, string reason);
}
