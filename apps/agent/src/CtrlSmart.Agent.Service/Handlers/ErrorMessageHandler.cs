using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Connection;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Handlers;

/// <summary>Logs <c>error</c> messages from the server. Nothing else to do: errors are informational.</summary>
internal sealed partial class ErrorMessageHandler(ILogger<ErrorMessageHandler> logger) : IMessageHandler
{
    /// <inheritdoc />
    public IReadOnlyCollection<string> MessageTypes { get; } = [Protocol.MessageTypes.Error];

    /// <inheritdoc />
    public Task HandleAsync(InboundMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.Payload is ErrorPayload error)
        {
            LogServerError(logger, error.Code, error.Message, error.RefId);
        }

        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Server error {Code}: {Description} (refId {RefId})")]
    private static partial void LogServerError(ILogger logger, string code, string description, Guid? refId);
}
