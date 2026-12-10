using System.Text.Json;

namespace CtrlSmart.Agent.Protocol;

/// <summary>
/// Validates one inbound text frame. Mirrors <c>parseMessage()</c> in packages/protocol, and
/// the rules in docs/protocol.md say what to do with each <see cref="ParseOutcome"/>.
/// </summary>
public static class MessageParser
{
    /// <summary>Parses <paramref name="frame"/> into an envelope and its typed payload.</summary>
    public static ParseResult Parse(string frame)
    {
        Envelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize(frame, ProtocolJsonContext.Default.Envelope);
        }
        catch (JsonException)
        {
            return ParseResult.Invalid(ReadableId(frame));
        }

        if (envelope is null || envelope.V != ProtocolVersion.Current || envelope.Payload.ValueKind != JsonValueKind.Object)
        {
            return ParseResult.Invalid(envelope?.Id);
        }

        if (!MessageCatalog.TryGetPayloadContract(envelope.Type, out var contract))
        {
            return ParseResult.UnknownType(envelope);
        }

        if (RequiresSessionId(envelope.Type) && envelope.SessionId is null)
        {
            return ParseResult.Invalid(envelope.Id);
        }

        try
        {
            var payload = envelope.Payload.Deserialize(contract);
            return payload is null ? ParseResult.Invalid(envelope.Id) : ParseResult.Ok(envelope, payload);
        }
        catch (JsonException)
        {
            return ParseResult.Invalid(envelope.Id);
        }
    }

    /// <summary>All <c>session.*</c> and <c>signal.*</c> messages carry the session id.</summary>
    public static bool RequiresSessionId(string type) =>
        type.StartsWith("session.", StringComparison.Ordinal) || type.StartsWith("signal.", StringComparison.Ordinal);

    private static Guid? ReadableId(string frame)
    {
        try
        {
            using var document = JsonDocument.Parse(frame);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("id", out var id)
                && id.ValueKind == JsonValueKind.String
                && Guid.TryParse(id.GetString(), out var parsed)
                ? parsed
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>What <see cref="MessageParser.Parse"/> found.</summary>
public enum ParseOutcome
{
    /// <summary>A known, valid message: handle it.</summary>
    Ok,

    /// <summary>A valid envelope with a type this agent does not know: log and ignore.</summary>
    UnknownType,

    /// <summary>Not a valid message: reply <c>error</c>/<c>invalid_message</c>, then ignore.</summary>
    Invalid,
}

/// <summary>Result of parsing one frame.</summary>
/// <param name="Outcome">Which case this is.</param>
/// <param name="Envelope">The envelope; null when <see cref="ParseOutcome.Invalid"/>.</param>
/// <param name="Payload">The typed payload record; set only when <see cref="ParseOutcome.Ok"/>.</param>
/// <param name="RefId">For <see cref="ParseOutcome.Invalid"/>: the message id, when it was readable.</param>
public sealed record ParseResult(ParseOutcome Outcome, Envelope? Envelope, object? Payload, Guid? RefId)
{
    internal static ParseResult Ok(Envelope envelope, object payload) => new(ParseOutcome.Ok, envelope, payload, null);

    internal static ParseResult UnknownType(Envelope envelope) => new(ParseOutcome.UnknownType, envelope, null, null);

    internal static ParseResult Invalid(Guid? refId) => new(ParseOutcome.Invalid, null, null, refId);
}
