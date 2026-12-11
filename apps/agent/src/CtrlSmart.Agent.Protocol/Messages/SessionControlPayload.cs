namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>Payload of <c>session.control</c>: the viewer switched remote control on or off (ADR-0009).</summary>
/// <param name="Enabled">True while the technician may use the mouse and keyboard.</param>
public sealed record SessionControlPayload(bool Enabled);
