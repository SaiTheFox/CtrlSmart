using CtrlSmart.Agent.Core.Ipc;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Connection;

namespace CtrlSmart.Agent.Service.Tests.Sessions;

/// <summary>Frames for session tests, written the way the real senders write them.</summary>
internal static class SessionFrames
{
    public static string Request(Guid sessionId) =>
        MessageWriter.Write(
            MessageTypes.SessionRequest,
            new SessionRequestPayload(
                new Technician("tech@example.com", "Tech"),
                [new IceServer(["stun:stun.cloudflare.com:3478"])]),
            ProtocolJsonContext.Default.SessionRequestPayload,
            sessionId);

    public static string Ready(Guid sessionId) => IpcMessages.WriteReady(sessionId, new DisplaySize(1920, 1080));

    public static string Offer(Guid sessionId) => Sdp(MessageTypes.SignalOffer, sessionId);

    public static string Answer(Guid sessionId) => Sdp(MessageTypes.SignalAnswer, sessionId);

    public static string Control(Guid sessionId, bool enabled) =>
        MessageWriter.Write(MessageTypes.SessionControl, new SessionControlPayload(enabled), ProtocolJsonContext.Default.SessionControlPayload, sessionId);

    public static string Command(Guid sessionId, string command) =>
        MessageWriter.Write(MessageTypes.SessionCommand, new SessionCommandPayload(command), ProtocolJsonContext.Default.SessionCommandPayload, sessionId);

    public static string End(Guid sessionId, string reason) =>
        MessageWriter.Write(MessageTypes.SessionEnd, new SessionEndPayload(reason), ProtocolJsonContext.Default.SessionEndPayload, sessionId);

    /// <summary>An inbound server message, as the dispatcher hands it to handlers.</summary>
    public static InboundMessage Inbound(string frame)
    {
        var parsed = MessageParser.Parse(frame);
        return new InboundMessage(parsed.Envelope!, parsed.Payload!);
    }

    private static string Sdp(string type, Guid sessionId) =>
        MessageWriter.Write(type, new SdpPayload("v=0"), ProtocolJsonContext.Default.SdpPayload, sessionId);
}
