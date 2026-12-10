namespace CtrlSmart.Agent.Desktop.Video;

/// <summary>Encodes NV12 frames to H.264 (brief §8.6: behind an interface so the encoder can change).</summary>
internal interface IVideoEncoder : IDisposable
{
    /// <summary>Encodes one frame.</summary>
    /// <param name="nv12">The frame, <see cref="OutputSize.Nv12Bytes"/> bytes.</param>
    /// <param name="timestamp">When the frame was captured, from the session clock.</param>
    /// <param name="forceKeyframe">True to make this frame a keyframe (viewer asked for one).</param>
    /// <returns>Zero or more Annex B access units ready to send.</returns>
    IReadOnlyList<byte[]> Encode(ReadOnlySpan<byte> nv12, TimeSpan timestamp, bool forceKeyframe);
}
