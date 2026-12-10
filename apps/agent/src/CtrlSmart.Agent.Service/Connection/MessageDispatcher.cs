using System.Collections.Frozen;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Connection;

/// <summary>Routes each inbound message to the one handler registered for its type.</summary>
internal sealed partial class MessageDispatcher
{
    private readonly FrozenDictionary<string, IMessageHandler> _handlers;
    private readonly ILogger<MessageDispatcher> _logger;

    /// <summary>Builds the routing table.</summary>
    /// <exception cref="InvalidOperationException">Two handlers claim the same type.</exception>
    public MessageDispatcher(IEnumerable<IMessageHandler> handlers, ILogger<MessageDispatcher> logger)
    {
        var table = new Dictionary<string, IMessageHandler>(StringComparer.Ordinal);
        foreach (var handler in handlers)
        {
            foreach (var type in handler.MessageTypes)
            {
                if (!table.TryAdd(type, handler))
                {
                    throw new InvalidOperationException($"Two message handlers registered for '{type}'.");
                }
            }
        }

        _handlers = table.ToFrozenDictionary(StringComparer.Ordinal);
        _logger = logger;
    }

    /// <summary>Passes <paramref name="message"/> to its handler; logs and drops it if there is none.</summary>
    public Task DispatchAsync(InboundMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (_handlers.TryGetValue(message.Envelope.Type, out var handler))
        {
            return handler.HandleAsync(message, cancellationToken);
        }

        LogNoHandler(_logger, message.Envelope.Type, message.Envelope.Id);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No handler for {MessageType} (message {MessageId}); ignored")]
    private static partial void LogNoHandler(ILogger logger, string messageType, Guid messageId);
}
