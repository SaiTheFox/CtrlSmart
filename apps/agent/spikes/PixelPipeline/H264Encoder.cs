using SharpGen.Runtime;
using Vortice.MediaFoundation;

namespace PixelPipeline;

// SPIKE: the Microsoft software H.264 encoder MFT, driven synchronously. NV12 in, Annex B out.
sealed class H264Encoder : IDisposable
{
    static readonly Guid LowLatency = new("9c27891a-ed7a-40e1-88e8-b22727a024ee"); // MF_LOW_LATENCY
    const uint SyncMft = 0x1, SortAndFilter = 0x40;
    const int BaselineProfile = 66; // eAVEncH264VProfile_Base
    const int ProgressiveInterlace = 2; // MFVideoInterlace_Progressive

    readonly IMFTransform _mft;
    readonly int _nv12Size;
    readonly int _outputSize;
    readonly bool _providesSamples;

    public string Name { get; }

    public H264Encoder(int width, int height, int fps, int bitrate)
    {
        MediaFactory.MFStartup(true).CheckError();
        var input = new RegisterTypeInfo { GuidMajorType = MediaTypeGuids.Video, GuidSubtype = VideoFormatGuids.NV12 };
        var output = new RegisterTypeInfo { GuidMajorType = MediaTypeGuids.Video, GuidSubtype = VideoFormatGuids.H264 };
        using var activates = MediaFactory.MFTEnumEx(TransformCategoryGuids.VideoEncoder, SyncMft | SortAndFilter, input, output);
        var activate = activates.First();
        Name = activate.FriendlyName;
        _mft = activate.ActivateObject<IMFTransform>();
        _mft.Attributes.Set(LowLatency, true);

        using (var outType = MediaFactory.MFCreateMediaType())
        {
            outType.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
            outType.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.H264);
            outType.Set(MediaTypeAttributeKeys.AvgBitrate, (uint)bitrate);
            outType.Set(MediaTypeAttributeKeys.FrameSize, MediaFactory.PackSize((uint)width, (uint)height));
            outType.Set(MediaTypeAttributeKeys.FrameRate, MediaFactory.PackRatio(fps, 1));
            outType.Set(MediaTypeAttributeKeys.PixelAspectRatio, MediaFactory.PackRatio(1, 1));
            outType.Set(MediaTypeAttributeKeys.InterlaceMode, (uint)ProgressiveInterlace);
            outType.Set(MediaTypeAttributeKeys.Mpeg2Profile, (uint)BaselineProfile);
            _mft.SetOutputType(0, outType, 0);
        }
        using (var inType = MediaFactory.MFCreateMediaType())
        {
            inType.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
            inType.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.NV12);
            inType.Set(MediaTypeAttributeKeys.FrameSize, MediaFactory.PackSize((uint)width, (uint)height));
            inType.Set(MediaTypeAttributeKeys.FrameRate, MediaFactory.PackRatio(fps, 1));
            inType.Set(MediaTypeAttributeKeys.PixelAspectRatio, MediaFactory.PackRatio(1, 1));
            inType.Set(MediaTypeAttributeKeys.InterlaceMode, (uint)ProgressiveInterlace);
            _mft.SetInputType(0, inType, 0);
        }
        var info = _mft.GetOutputStreamInfo(0);
        _providesSamples = (info.Flags & (int)OutputStreamInfoFlags.OutputStreamProvidesSamples) != 0;
        _outputSize = Math.Max(info.Size, width * height);
        _nv12Size = width * height * 3 / 2;
        _mft.ProcessMessage(TMessageType.MessageNotifyBeginStreaming, UIntPtr.Zero);
        _mft.ProcessMessage(TMessageType.MessageNotifyStartOfStream, UIntPtr.Zero);
    }

    /// fillNv12 writes the frame into the encoder's input buffer. Returns encoded Annex B frames.
    public unsafe List<byte[]> Encode(long timestamp100ns, Action<IntPtr> fillNv12)
    {
        using (var buffer = MediaFactory.MFCreateMemoryBuffer(_nv12Size))
        using (var sample = MediaFactory.MFCreateSample())
        {
            buffer.Lock(out var ptr, out _, out _);
            fillNv12(ptr);
            buffer.Unlock();
            buffer.CurrentLength = _nv12Size;
            sample.AddBuffer(buffer);
            sample.SampleTime = timestamp100ns;
            sample.SampleDuration = 0;
            _mft.ProcessInput(0, sample, 0);
        }
        var frames = new List<byte[]>();
        while (true)
        {
            IMFSample? outSample = null;
            if (!_providesSamples)
            {
                outSample = MediaFactory.MFCreateSample();
                outSample.AddBuffer(MediaFactory.MFCreateMemoryBuffer(_outputSize));
            }
            var data = new OutputDataBuffer { StreamID = 0, Sample = outSample! };
            Result r = _mft.ProcessOutput(ProcessOutputFlags.None, 1, ref data, out _);
            if (r == Vortice.MediaFoundation.ResultCode.TransformNeedMoreInput)
            {
                outSample?.Dispose();
                break;
            }
            r.CheckError();
            using (var contiguous = data.Sample.ConvertToContiguousBuffer())
            {
                contiguous.Lock(out var p, out _, out var len);
                frames.Add(new ReadOnlySpan<byte>((void*)p, len).ToArray());
                contiguous.Unlock();
            }
            data.Sample.Dispose();
        }
        return frames;
    }

    public void Dispose()
    {
        _mft.Dispose();
        MediaFactory.MFShutdown();
    }
}
