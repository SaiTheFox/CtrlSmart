namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>
/// Payload of <c>session.request</c>: a technician wants to view the screen.
/// Mirrors packages/protocol/src/messages/session.ts.
/// </summary>
/// <param name="Technician">Who is asking; shown in the session indicator.</param>
/// <param name="IceServers">ICE servers for the peer connection.</param>
public sealed record SessionRequestPayload(Technician Technician, IReadOnlyList<IceServer> IceServers);

/// <summary>The technician behind a session.</summary>
/// <param name="Email">Sign-in email.</param>
/// <param name="DisplayName">Name shown on the endpoint.</param>
public sealed record Technician(string Email, string DisplayName);

/// <summary>One ICE server, as <c>RTCPeerConnection</c> takes it.</summary>
/// <param name="Urls">STUN/TURN URLs.</param>
/// <param name="Username">TURN username, if any.</param>
/// <param name="Credential">TURN credential, if any.</param>
public sealed record IceServer(IReadOnlyList<string> Urls, string? Username = null, string? Credential = null);
