using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Desktop.Transport;

/// <summary>
/// The WebRTC peer that carries the video (brief §8.6: behind an interface so the stack can be
/// replaced, ADR-0006) and the viewer's input (ADR-0009). The agent is the offerer: it sends one
/// video track and opens the <c>input</c> data channel.
/// </summary>
internal interface IMediaTransport : IDisposable
{
    /// <summary>A local ICE candidate to send to the viewer.</summary>
    event Action<IcePayload>? LocalCandidate;

    /// <summary>A text message arrived on the <c>input</c> data channel. Raised on the transport's thread.</summary>
    event Action<string>? InputReceived;

    /// <summary>The viewer lost data and needs a keyframe (RTCP PLI/FIR).</summary>
    event Action? KeyframeRequested;

    /// <summary>Completes when media can flow; faults if the connection fails first.</summary>
    Task Connected { get; }

    /// <summary>Completes when a connection that was up has failed or closed.</summary>
    Task Closed { get; }

    /// <summary>Opens the <c>input</c> data channel, creates the offer and sets it as the local description.</summary>
    Task<string> CreateOfferAsync();

    /// <summary>Applies the viewer's answer. False if it was not acceptable.</summary>
    bool SetAnswer(string sdp);

    /// <summary>Adds a candidate from the viewer; end-of-candidates markers are ignored.</summary>
    void AddRemoteCandidate(IcePayload candidate);

    /// <summary>Sends one H.264 access unit captured at <paramref name="timestamp"/>.</summary>
    void SendFrame(TimeSpan timestamp, byte[] accessUnit);
}
