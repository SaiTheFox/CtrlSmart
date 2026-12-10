namespace CtrlSmart.Agent.Protocol.Api;

/// <summary>
/// Body of <c>POST /agent/v1/enroll</c>. Mirrors packages/protocol/src/api/agent-enrollment.ts.
/// </summary>
/// <param name="EnrollmentToken">The plaintext enrollment token. Never logged or stored.</param>
/// <param name="AgentVersion">Version of the agent build.</param>
/// <param name="Hostname">Computer name.</param>
/// <param name="OsName">Product name.</param>
/// <param name="OsVersion">Major.minor version.</param>
/// <param name="OsBuild">Build and revision.</param>
public sealed record EnrollRequest(
    string EnrollmentToken,
    string AgentVersion,
    string Hostname,
    string OsName,
    string OsVersion,
    string OsBuild);

/// <summary>Response of <c>POST /agent/v1/enroll</c>: the device's credentials, returned once.</summary>
/// <param name="DeviceId">The new device id.</param>
/// <param name="DeviceSecret">The device secret. Stored protected; never logged.</param>
public sealed record EnrollResponse(Guid DeviceId, string DeviceSecret);
