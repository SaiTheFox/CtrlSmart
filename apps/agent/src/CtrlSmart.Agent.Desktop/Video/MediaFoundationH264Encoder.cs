using CtrlSmart.Agent.Protocol.Messages;
using SharpGen.Runtime;
using Vortice.MediaFoundation;

namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>
/// The H.264 encoder that ships with Windows (ADR-0006), driven synchronously: Baseline profile
/// (what browsers decode in WebRTC), low-latency mode, NV12 in, Annex B out.
/// </summary>
internal sealed unsafe class MediaFoundationH264Encoder : IVideoEncoder
{
    /// <summary>Bitrate for a 1920×1080 frame; smaller outputs get proportionally less (ADR-0006 measured 8 Mbit/s).</summary>
    private const int FullHdBitrateBitsPerSecond = 8_000_000;
    private const int MinimumBitrateBitsPerSecond = 2_000_000;
    private const int FullHdPixels = 1920 * 1080;

    // Values from mfapi.h and codecapi.h that Vortice does not name.
    private const uint SynchronousMftsOnly = 0x1;
    private const uint SortAndFilter = 0x40;
    private const uint BaselineProfile = 66;
    private const uint ProgressiveInterlaceMode = 2;
    private static readonly Guid LowLatencyAttribute = new("9c27891a-ed7a-40e1-88e8-b22727a024ee");

    private readonly IMFTransform _transform;
    private readonly KeyframeControl? _keyframes;
    private readonly int _frameBytes;
    private readonly long _frameDurationTicks;
    private readonly int _outputBufferBytes;
    private readonly bool _transformAllocatesOutput;

    /// <summary>Creates and starts the encoder.</summary>
    /// <exception cref="NotSupportedException">No H.264 encoder is installed (Windows "N" without the Media Feature Pack).</exception>
    public MediaFoundationH264Encoder(DisplaySize size, int framesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(size);
        MediaFactory.MFStartup(true).CheckError();
        try
        {
            _transform = CreateTransform(out var name);
            Name = name;
            _transform.Attributes.Set(LowLatencyAttribute, true);
            using (var outputType = OutputType(size, framesPerSecond))
            using (var inputType = InputType(size, framesPerSecond))
            {
                // Output first: the encoder only lists input types once it knows what to produce.
                _transform.SetOutputType(0, outputType, 0);
                _transform.SetInputType(0, inputType, 0);
            }
            var streamInfo = _transform.GetOutputStreamInfo(0);
            _transformAllocatesOutput = (streamInfo.Flags & (int)OutputStreamInfoFlags.OutputStreamProvidesSamples) != 0;
            _outputBufferBytes = Math.Max(streamInfo.Size, size.Width * size.Height);
            _frameBytes = OutputSize.Nv12Bytes(size);
            _frameDurationTicks = TimeSpan.TicksPerSecond / framesPerSecond;
            _keyframes = KeyframeControl.For(_transform.NativePointer);
            _transform.ProcessMessage(TMessageType.MessageNotifyBeginStreaming, UIntPtr.Zero);
            _transform.ProcessMessage(TMessageType.MessageNotifyStartOfStream, UIntPtr.Zero);
        }
        catch
        {
            _keyframes?.Dispose();
            _transform?.Dispose();
            MediaFactory.MFShutdown();
            throw;
        }
    }

    /// <summary>The encoder's friendly name, for the log.</summary>
    public string Name { get; }

    /// <summary>True when keyframes can be forced; otherwise recovery waits for the next scheduled one.</summary>
    public bool CanForceKeyframes => _keyframes is not null;

    /// <inheritdoc />
    public IReadOnlyList<byte[]> Encode(ReadOnlySpan<byte> nv12, TimeSpan timestamp, bool forceKeyframe)
    {
        if (forceKeyframe)
        {
            _keyframes?.ForceKeyframe();
        }

        using (var buffer = MediaFactory.MFCreateMemoryBuffer(_frameBytes))
        using (var sample = MediaFactory.MFCreateSample())
        {
            buffer.Lock(out var pointer, out _, out _);
            try
            {
                nv12[.._frameBytes].CopyTo(new Span<byte>((void*)pointer, _frameBytes));
            }
            finally
            {
                buffer.Unlock();
            }

            buffer.CurrentLength = _frameBytes;
            sample.AddBuffer(buffer);
            sample.SampleTime = timestamp.Ticks;
            // The encoder refuses samples without a duration (MF_E_NO_SAMPLE_DURATION); the nominal
            // frame interval is right for rate control even when frames come less often.
            sample.SampleDuration = _frameDurationTicks;
            _transform.ProcessInput(0, sample, 0);
        }

        return DrainOutput();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _keyframes?.Dispose();
        _transform.Dispose();
        MediaFactory.MFShutdown();
    }

    /// <summary>Bitrate for an output size, scaled from the 1080p figure.</summary>
    public static int TargetBitrate(DisplaySize size)
    {
        ArgumentNullException.ThrowIfNull(size);
        var scaled = (long)FullHdBitrateBitsPerSecond * size.Width * size.Height / FullHdPixels;
        return (int)Math.Clamp(scaled, MinimumBitrateBitsPerSecond, FullHdBitrateBitsPerSecond);
    }

    private List<byte[]> DrainOutput()
    {
        var accessUnits = new List<byte[]>();
        while (true)
        {
            IMFSample? provided = null;
            if (!_transformAllocatesOutput)
            {
                provided = MediaFactory.MFCreateSample();
                using var buffer = MediaFactory.MFCreateMemoryBuffer(_outputBufferBytes);
                provided.AddBuffer(buffer);
            }

            var output = new OutputDataBuffer { StreamID = 0, Sample = provided! };
            Result result = _transform.ProcessOutput(ProcessOutputFlags.None, 1, ref output, out _);
            if (result == Vortice.MediaFoundation.ResultCode.TransformNeedMoreInput)
            {
                provided?.Dispose();
                return accessUnits;
            }

            result.CheckError();
            using var produced = output.Sample;
            using var contiguous = produced.ConvertToContiguousBuffer();
            contiguous.Lock(out var pointer, out _, out var length);
            try
            {
                accessUnits.Add(new ReadOnlySpan<byte>((void*)pointer, length).ToArray());
            }
            finally
            {
                contiguous.Unlock();
            }
        }
    }

    private static IMFTransform CreateTransform(out string name)
    {
        var input = new RegisterTypeInfo { GuidMajorType = MediaTypeGuids.Video, GuidSubtype = VideoFormatGuids.NV12 };
        var output = new RegisterTypeInfo { GuidMajorType = MediaTypeGuids.Video, GuidSubtype = VideoFormatGuids.H264 };
        using var activates = MediaFactory.MFTEnumEx(TransformCategoryGuids.VideoEncoder, SynchronousMftsOnly | SortAndFilter, input, output);
        var activate = activates.FirstOrDefault()
            ?? throw new NotSupportedException("No H.264 encoder is installed (Windows N editions need the Media Feature Pack).");
        name = activate.FriendlyName;
        return activate.ActivateObject<IMFTransform>();
    }

    private static IMFMediaType OutputType(DisplaySize size, int framesPerSecond)
    {
        var type = VideoType(VideoFormatGuids.H264, size, framesPerSecond);
        type.Set(MediaTypeAttributeKeys.AvgBitrate, (uint)TargetBitrate(size));
        type.Set(MediaTypeAttributeKeys.Mpeg2Profile, BaselineProfile);
        return type;
    }

    private static IMFMediaType InputType(DisplaySize size, int framesPerSecond) =>
        VideoType(VideoFormatGuids.NV12, size, framesPerSecond);

    private static IMFMediaType VideoType(Guid subtype, DisplaySize size, int framesPerSecond)
    {
        var type = MediaFactory.MFCreateMediaType();
        type.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
        type.Set(MediaTypeAttributeKeys.Subtype, subtype);
        type.Set(MediaTypeAttributeKeys.FrameSize, MediaFactory.PackSize((uint)size.Width, (uint)size.Height));
        type.Set(MediaTypeAttributeKeys.FrameRate, MediaFactory.PackRatio(framesPerSecond, 1));
        type.Set(MediaTypeAttributeKeys.PixelAspectRatio, MediaFactory.PackRatio(1, 1));
        type.Set(MediaTypeAttributeKeys.InterlaceMode, ProgressiveInterlaceMode);
        return type;
    }
}
