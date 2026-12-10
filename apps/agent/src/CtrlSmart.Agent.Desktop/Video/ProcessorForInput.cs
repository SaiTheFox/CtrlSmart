using CtrlSmart.Agent.Protocol.Messages;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>
/// The parts of <see cref="GpuNv12Converter"/> that depend on the input size: a copy of the
/// desktop image (Desktop Duplication's own texture cannot be bound to the video processor), the
/// processor itself, and its input and output views.
/// </summary>
internal sealed class ProcessorForInput : IDisposable
{
    private readonly ID3D11VideoProcessorEnumerator _enumerator;
    private readonly ID3D11VideoProcessor _processor;
    private readonly ID3D11VideoProcessorInputView _inputView;
    private readonly ID3D11VideoProcessorOutputView _outputView;

    private ProcessorForInput(
        ID3D11Texture2D input,
        ID3D11VideoProcessorEnumerator enumerator,
        ID3D11VideoProcessor processor,
        ID3D11VideoProcessorInputView inputView,
        ID3D11VideoProcessorOutputView outputView)
    {
        Input = input;
        _enumerator = enumerator;
        _processor = processor;
        _inputView = inputView;
        _outputView = outputView;
    }

    /// <summary>Where each desktop image is copied before processing.</summary>
    public ID3D11Texture2D Input { get; }

    /// <exception cref="NotSupportedException">The processor cannot take BGRA in or write NV12 out.</exception>
    public static ProcessorForInput Create(
        ID3D11Device device,
        ID3D11VideoDevice videoDevice,
        ID3D11Texture2D nv12Output,
        int sourceWidth,
        int sourceHeight,
        DisplaySize output,
        Rational frameRate)
    {
        var content = new VideoProcessorContentDescription
        {
            InputFrameFormat = VideoFrameFormat.Progressive,
            InputFrameRate = frameRate,
            InputWidth = (uint)sourceWidth,
            InputHeight = (uint)sourceHeight,
            OutputFrameRate = frameRate,
            OutputWidth = (uint)output.Width,
            OutputHeight = (uint)output.Height,
            Usage = VideoUsage.OptimalSpeed,
        };
        var enumerator = videoDevice.CreateVideoProcessorEnumerator(content);
        if ((enumerator.CheckVideoProcessorFormat(Format.B8G8R8A8_UNorm) & VideoProcessorFormatSupport.Input) == 0
            || (enumerator.CheckVideoProcessorFormat(Format.NV12) & VideoProcessorFormatSupport.Output) == 0)
        {
            enumerator.Dispose();
            throw new NotSupportedException("The video processor cannot convert BGRA to NV12.");
        }

        var input = device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)sourceWidth,
            Height = (uint)sourceHeight,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.RenderTarget,
        });
        var processor = videoDevice.CreateVideoProcessor(enumerator, 0);
        var inputView = videoDevice.CreateVideoProcessorInputView(
            input,
            enumerator,
            new VideoProcessorInputViewDescription { ViewDimension = VideoProcessorInputViewDimension.Texture2D });
        var outputView = videoDevice.CreateVideoProcessorOutputView(
            nv12Output,
            enumerator,
            new VideoProcessorOutputViewDescription { ViewDimension = VideoProcessorOutputViewDimension.Texture2D });
        return new ProcessorForInput(input, enumerator, processor, inputView, outputView);
    }

    /// <summary>True when images of this description can be processed without rebuilding.</summary>
    public bool Accepts(Texture2DDescription image) =>
        image.Width == Input.Description.Width && image.Height == Input.Description.Height;

    /// <summary>Converts and scales <see cref="Input"/> into the NV12 output.</summary>
    public void Blt(ID3D11VideoContext videoContext)
    {
        ArgumentNullException.ThrowIfNull(videoContext);
        videoContext.VideoProcessorBlt(
            _processor,
            _outputView,
            0,
            1,
            [new VideoProcessorStream { Enable = true, InputSurface = _inputView }]);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _outputView.Dispose();
        _inputView.Dispose();
        _processor.Dispose();
        _enumerator.Dispose();
        Input.Dispose();
    }
}
