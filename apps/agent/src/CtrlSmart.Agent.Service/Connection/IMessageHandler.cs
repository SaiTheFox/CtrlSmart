using CtrlSmart.Agent.Protocol;

namespace CtrlSmart.Agent.Service.Connection;

/// <summary>
/// Handles one family of inbound messages (brief §8.2). Handlers run on the receive loop,
/// so anything slow (launching the helper) must be started in the background, not awaited.
/// </summary>
internal interface IMessageHandler
{
    /// <summary>The message types this handler owns. Each type has exactly one handler.</summary>
    IReadOnlyCollection<string> MessageTypes { get; }

    /// <summary>Handles one validated message.</summary>
    Task HandleAsync(InboundMessage message, CancellationToken cancellationToken);
}

/// <summary>A validated inbound message: the envelope and its typed payload record.</summary>
/// <param name="Envelope">The envelope as received.</param>
/// <param name="Payload">The payload, of the record type <see cref="MessageCatalog"/> maps the type to.</param>
internal sealed record InboundMessage(Envelope Envelope, object Payload);
