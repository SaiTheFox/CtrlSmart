namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>
/// Payload of an <c>error</c> message. Mirrors packages/protocol/src/messages/error.ts.
/// </summary>
/// <param name="Code">Machine-readable code; known values are in <see cref="ProtocolErrorCodes"/>.</param>
/// <param name="Message">Human-readable description.</param>
/// <param name="RefId">The <c>id</c> of the message this error replies to, when there is one.</param>
public sealed record ErrorPayload(string Code, string Message, Guid? RefId = null);
