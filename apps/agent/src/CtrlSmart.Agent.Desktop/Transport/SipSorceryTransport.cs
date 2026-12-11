using System.Net;
using CtrlSmart.Agent.Protocol.Messages;
using Microsoft.Extensions.Logging;
using SIPSorcery.Net;
using IceServer = CtrlSmart.Agent.Protocol.Messages.IceServer;
using SIPSorceryMedia.Abstractions;

namespace CtrlSmart.Agent.Desktop.Transport;

/// <summary>
/// <see cref="IMediaTransport"/> on SIPSorcery's <c>RTCPeerConnection</c> (ADR-0006): one
/// send-only H.264 Baseline track, the <c>input</c> data channel (ADR-0009), ICE servers from
/// <c>session.request</c>.
/// </summary>
internal sealed partial class SipSorceryTransport : IMediaTransport
{
    /// <summary>RTP payload type for H.264; any dynamic type works, the answer echoes it.</summary>
    private const int H264PayloadType = 96;
    private const int RtpClockRateHz = 90_000;

    /// <summary>The data channel the viewer sends input on. SCTP defaults make it reliable and ordered.</summary>
    private const string InputChannelLabel = "input";

    /// <summary>Baseline 3.1, packetization mode 1: what browsers expect from a WebRTC H.264 sender.</summary>
    private const string H264FormatParameters = "packetization-mode=1;profile-level-id=42e01f;level-asymmetry-allowed=1";

    private readonly RTCPeerConnection _peer;
    private readonly ILogger _logger;
    private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private RTCDataChannel? _inputChannel;

    /// <summary>Creates the peer connection with its video track.</summary>
    public SipSorceryTransport(IEnumerable<IceServer> iceServers, ILogger logger)
    {
        _logger = logger;
        _peer = new RTCPeerConnection(new RTCConfiguration { iceServers = IceCandidates.ToRtcIceServers(iceServers) });
        var format = new VideoFormat(VideoCodecsEnum.H264, H264PayloadType, RtpClockRateHz, H264FormatParameters);
        _peer.addTrack(new MediaStreamTrack(format, MediaStreamStatusEnum.SendOnly));
        _peer.onicecandidate += OnLocalCandidate;
        _peer.onconnectionstatechange += OnConnectionStateChange;
        _peer.OnReceiveReport += OnReceiveReport;
    }

    /// <inheritdoc />
    public event Action<IcePayload>? LocalCandidate;

    /// <inheritdoc />
    public event Action<string>? InputReceived;

    /// <inheritdoc />
    public event Action? KeyframeRequested;

    /// <inheritdoc />
    public Task Connected => _connected.Task;

    /// <inheritdoc />
    public Task Closed => _closed.Task;

    /// <inheritdoc />
    public async Task<string> CreateOfferAsync()
    {
        // Created before the offer so the offer carries the data channel's (SCTP) section.
        _inputChannel = await _peer.createDataChannel(InputChannelLabel).ConfigureAwait(false);
        _inputChannel.onmessage += OnInputMessage;
        var offer = _peer.createOffer(null);
        await _peer.setLocalDescription(offer).ConfigureAwait(false);
        return offer.sdp;
    }

    /// <inheritdoc />
    public bool SetAnswer(string sdp)
    {
        var result = _peer.setRemoteDescription(new RTCSessionDescriptionInit { type = RTCSdpType.answer, sdp = sdp });
        if (result != SetDescriptionResultEnum.OK)
        {
            LogAnswerRejected(_logger, result);
            return false;
        }

        return true;
    }

    /// <inheritdoc />
    public void AddRemoteCandidate(IcePayload candidate)
    {
        if (IceCandidates.FromPayload(candidate) is { } init)
        {
            _peer.addIceCandidate(init);
        }
    }

    /// <inheritdoc />
    public void SendFrame(TimeSpan timestamp, byte[] accessUnit) =>
        _peer.SendVideoAt((uint)(timestamp.Ticks * RtpClockRateHz / TimeSpan.TicksPerSecond), accessUnit);

    /// <inheritdoc />
    public void Dispose()
    {
        _peer.onicecandidate -= OnLocalCandidate;
        _peer.onconnectionstatechange -= OnConnectionStateChange;
        _peer.OnReceiveReport -= OnReceiveReport;
        if (_inputChannel is not null)
        {
            _inputChannel.onmessage -= OnInputMessage;
        }

        _peer.close();
        _peer.Dispose();
        _connected.TrySetCanceled();
        _closed.TrySetResult();
    }

    private void OnLocalCandidate(RTCIceCandidate candidate) =>
        LocalCandidate?.Invoke(IceCandidates.ToPayload(candidate.ToString(), candidate.sdpMid, candidate.sdpMLineIndex));

    private void OnInputMessage(RTCDataChannel channel, DataChannelPayloadProtocols protocol, byte[] data)
    {
        // Input is JSON text; binary messages have no meaning here.
        if (protocol is DataChannelPayloadProtocols.WebRTC_String or DataChannelPayloadProtocols.WebRTC_String_Empty)
        {
            InputReceived?.Invoke(System.Text.Encoding.UTF8.GetString(data));
        }
    }

    private void OnConnectionStateChange(RTCPeerConnectionState state)
    {
        LogConnectionState(_logger, state);
        switch (state)
        {
            case RTCPeerConnectionState.connected:
                _connected.TrySetResult();
                break;
            case RTCPeerConnectionState.failed or RTCPeerConnectionState.closed or RTCPeerConnectionState.disconnected:
                // Before it connected this is a failure to connect; afterwards, the end of the session.
                _connected.TrySetException(new IOException($"The peer connection {state} before media could flow."));
                _closed.TrySetResult();
                break;
        }
    }

    private void OnReceiveReport(IPEndPoint remote, SDPMediaTypesEnum media, RTCPCompoundPacket report)
    {
        if (report.Feedback is { Header.PacketType: RTCPReportTypesEnum.PSFB } feedback
            && feedback.Header.PayloadFeedbackMessageType is PSFBFeedbackTypesEnum.PLI or PSFBFeedbackTypesEnum.FIR)
        {
            KeyframeRequested?.Invoke();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Peer connection {State}")]
    private static partial void LogConnectionState(ILogger logger, RTCPeerConnectionState state);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The viewer's answer was not accepted: {Result}")]
    private static partial void LogAnswerRejected(ILogger logger, SetDescriptionResultEnum result);
}
