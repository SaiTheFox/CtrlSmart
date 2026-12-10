namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>
/// Payload of <c>agent.hello</c>, sent right after the agent's WebSocket opens.
/// Mirrors packages/protocol/src/messages/agent.ts.
/// </summary>
/// <param name="AgentVersion">Version of the agent build.</param>
/// <param name="Hostname">Computer name.</param>
/// <param name="OsName">Product name, e.g. "Windows 11 Pro".</param>
/// <param name="OsVersion">Major.minor version, e.g. "10.0".</param>
/// <param name="OsBuild">Build and revision, e.g. "26100.2605".</param>
public sealed record AgentHelloPayload(
    string AgentVersion,
    string Hostname,
    string OsName,
    string OsVersion,
    string OsBuild);
