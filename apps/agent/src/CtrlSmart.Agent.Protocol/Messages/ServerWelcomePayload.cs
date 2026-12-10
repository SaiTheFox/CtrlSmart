namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>Payload of <c>server.welcome</c>, the reply to <c>agent.hello</c>.</summary>
/// <param name="DeviceId">The device id the server recognised from the credentials.</param>
/// <param name="ServerTime">Server time, Unix epoch milliseconds.</param>
/// <param name="HeartbeatIntervalSec">How often to send the <c>ping</c> heartbeat.</param>
public sealed record ServerWelcomePayload(Guid DeviceId, long ServerTime, int HeartbeatIntervalSec);
