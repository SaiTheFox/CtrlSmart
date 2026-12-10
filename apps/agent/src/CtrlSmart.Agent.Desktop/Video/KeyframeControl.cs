using System.Runtime.InteropServices;
using Windows.Win32.Media.MediaFoundation;
using Windows.Win32.System.Variant;

namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>
/// Forces the next encoded frame to be a keyframe through the encoder's <c>ICodecAPI</c>
/// (ADR-0006), so a viewer that lost packets (PLI/FIR) recovers at once instead of waiting
/// for the next scheduled keyframe. Owns one COM reference.
/// </summary>
internal sealed unsafe class KeyframeControl : IDisposable
{
    /// <summary><c>CODECAPI_AVEncVideoForceKeyFrame</c> (codecapi.h); not in the Win32 metadata CsWin32 reads.</summary>
    private static readonly Guid ForceKeyFrameApi = new("398c1b98-8353-475a-9ef2-8f265d260345");

    private ICodecAPI* _codecApi;

    private KeyframeControl(ICodecAPI* codecApi) => _codecApi = codecApi;

    /// <summary>Gets <c>ICodecAPI</c> from the encoder MFT; null if it does not expose it.</summary>
    public static KeyframeControl? For(nint encoder)
    {
        var interfaceId = ICodecAPI.IID_Guid;
        return Marshal.QueryInterface(encoder, in interfaceId, out var codecApi) == 0
            ? new KeyframeControl((ICodecAPI*)codecApi)
            : null;
    }

    /// <summary>Asks for a keyframe on the next input frame.</summary>
    public void ForceKeyframe()
    {
        ObjectDisposedException.ThrowIf(_codecApi is null, this);
        var api = ForceKeyFrameApi;
        VARIANT value = default;
        value.Anonymous.Anonymous.vt = VARENUM.VT_UI4;
        value.Anonymous.Anonymous.Anonymous.ulVal = 1;
        // The generated binding throws a COMException when the call fails.
        _codecApi->SetValue(&api, &value);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_codecApi is not null)
        {
            _codecApi->Release();
            _codecApi = null;
        }
    }
}
