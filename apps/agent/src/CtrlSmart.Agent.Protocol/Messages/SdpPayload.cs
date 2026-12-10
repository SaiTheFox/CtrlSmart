namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>Payload of <c>signal.offer</c> and <c>signal.answer</c>.</summary>
/// <param name="Sdp">The session description.</param>
public sealed record SdpPayload(string Sdp);
