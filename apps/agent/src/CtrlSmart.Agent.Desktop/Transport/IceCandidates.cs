using CtrlSmart.Agent.Protocol.Messages;
using SIPSorcery.Net;
using IceServer = CtrlSmart.Agent.Protocol.Messages.IceServer;

namespace CtrlSmart.Agent.Desktop.Transport;

/// <summary>Converts ICE candidates between the protocol's <c>signal.ice</c> payload and SIPSorcery.</summary>
internal static class IceCandidates
{
    private const string CandidatePrefix = "candidate:";

    /// <summary>A local candidate as the browser's <c>addIceCandidate</c> expects it.</summary>
    public static IcePayload ToPayload(string candidateLine, string? sdpMid, int sdpMLineIndex) =>
        new(
            candidateLine.StartsWith(CandidatePrefix, StringComparison.Ordinal) ? candidateLine : CandidatePrefix + candidateLine,
            sdpMid,
            sdpMLineIndex);

    /// <summary>A viewer candidate for SIPSorcery; null for the end-of-candidates marker or a bad index.</summary>
    public static RTCIceCandidateInit? FromPayload(IcePayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (string.IsNullOrEmpty(payload.Candidate) || payload.SdpMLineIndex is < 0 or > ushort.MaxValue)
        {
            return null;
        }

        return new RTCIceCandidateInit
        {
            candidate = payload.Candidate,
            sdpMid = payload.SdpMid,
            sdpMLineIndex = (ushort)(payload.SdpMLineIndex ?? 0),
        };
    }

    /// <summary>ICE servers from <c>session.request</c>, one SIPSorcery entry per URL.</summary>
    public static List<RTCIceServer> ToRtcIceServers(IEnumerable<IceServer> servers) =>
        [.. servers.SelectMany(server => server.Urls.Select(url => new RTCIceServer
        {
            urls = url,
            username = server.Username,
            credential = server.Credential,
        }))];
}
