using System.Text.Json;

namespace CtrlSmart.Agent.Protocol;

/// <summary>
/// The envelope every message travels in (docs/protocol.md). The payload stays raw JSON
/// here and is read with the contract <see cref="MessageCatalog"/> gives for <see cref="Type"/>.
/// </summary>
/// <remarks>
/// Optional fields have a default value and come last: with
/// <c>RespectRequiredConstructorParameters</c>, a parameter without a default is required.
/// </remarks>
/// <param name="V">Protocol major version; see <see cref="ProtocolVersion"/>.</param>
/// <param name="Type">Message type; see <see cref="MessageTypes"/>.</param>
/// <param name="Id">Unique id of this message, used to correlate error replies and logs.</param>
/// <param name="Payload">The message body, validated against the schema for <paramref name="Type"/>.</param>
/// <param name="SessionId">Remote session id; required for <c>session.*</c> and <c>signal.*</c>.</param>
public sealed record Envelope(int V, string Type, Guid Id, JsonElement Payload, Guid? SessionId = null);
