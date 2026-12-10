namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>Payload of <c>session.accepted</c>: the helper is running and an offer follows.</summary>
/// <param name="Display">Size of the video the agent sends.</param>
public sealed record SessionAcceptedPayload(DisplaySize Display);

/// <summary>A video size in pixels.</summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public sealed record DisplaySize(int Width, int Height);
