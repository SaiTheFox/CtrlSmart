using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace CtrlSmart.Agent.Protocol;

/// <summary>Serializes outbound messages in the protocol envelope with a fresh id.</summary>
public static class MessageWriter
{
    /// <summary>Builds the JSON text frame for one message.</summary>
    /// <typeparam name="TPayload">The payload record type.</typeparam>
    /// <param name="type">Message type; see <see cref="MessageTypes"/>.</param>
    /// <param name="payload">The payload.</param>
    /// <param name="payloadContract">Its contract from <see cref="ProtocolJsonContext"/>.</param>
    /// <param name="sessionId">Required for <c>session.*</c> and <c>signal.*</c>.</param>
    public static string Write<TPayload>(
        string type,
        TPayload payload,
        JsonTypeInfo<TPayload> payloadContract,
        Guid? sessionId = null)
    {
        if (MessageParser.RequiresSessionId(type) && sessionId is null)
        {
            throw new ArgumentException($"{type} messages need a session id.", nameof(sessionId));
        }

        var envelope = new Envelope(
            ProtocolVersion.Current,
            type,
            Guid.NewGuid(),
            JsonSerializer.SerializeToElement(payload, payloadContract),
            sessionId);
        return JsonSerializer.Serialize(envelope, ProtocolJsonContext.Default.Envelope);
    }
}
